# ObdScanner

The server side of a car diagnostics scanner. It reads engine data and fault codes in the format of an
ELM327 OBD-II adapter, saves them, and shows the history of each car.

**Status:** everything runs against a simulator. It has not been tested with a real adapter or a real car.

## How it works

```mermaid
flowchart LR
    Car -. OBD-II .-> Adapter[ELM327 adapter]
    Adapter -. WiFi .-> ESP32
    ESP32 -. later, over normal WiFi .-> API
    Simulator -- TCP --> Send[send command]
    Send -- JSON --> API
    API --> DB[(PostgreSQL)]
```

The dotted path is the goal and is not built yet. The solid path is what works today: the simulator replaces
the car and the adapter, and the `send` command does the job of the ESP32.

The ESP32 can not be connected to the adapter and the internet at the same time. It therefore reads everything
first and sends it afterwards, all at once. This affects the API in two ways:

- **The same session can be sent twice**, for example if the ESP32 loses WiFi before it gets the answer. The ESP32
  creates the session id, and that id is the primary key in the database, so a session is only saved once.
- **The ESP32 has no reliable clock.** The server sets the time when a session is received, and each measurement
  has the number of milliseconds since the session started.

| Project | What it does |
|---|---|
| `src/ObdScanner.Protocol` | Parses the text replies from an ELM327. No dependencies. |
| `src/ObdScanner.Simulator` | A pretend adapter over TCP, and the `send` command. |
| `src/ObdScanner.Api` | ASP.NET Core Minimal API with EF Core and PostgreSQL. |

## Run it

You need the .NET 10 SDK and Docker. The commands are for macOS and Linux.

### 1. Set up the database and the secrets (first time only)

The database password is saved in `.env`, which git ignores. The API key and the connection string are saved
in user-secrets, outside the repository.

```bash
echo "POSTGRES_PASSWORD=$(openssl rand -hex 16)" > .env
source .env
dotnet user-secrets set ApiKey "$(openssl rand -hex 32)" --project src/ObdScanner.Api
dotnet user-secrets set "ConnectionStrings:Database" "Host=localhost;Port=5433;Database=obdscanner;Username=obd;Password=$POSTGRES_PASSWORD" --project src/ObdScanner.Api
docker compose up -d --wait
dotnet restore
dotnet tool restore
dotnet ef database update --project src/ObdScanner.Api
```

### 2. Start the API and the simulator, each in its own terminal

```bash
dotnet run --project src/ObdScanner.Api
```

```bash
dotnet run --project src/ObdScanner.Simulator -- fault
```

The simulator listens on port 35000. Scenarios: `idle`, `driving`, `fault`, `ignition-off` and `flaky [seed]`.

### 3. Add a car, read it and look at the result, in a third terminal

```bash
export ApiKey=$(dotnet user-secrets list --project src/ObdScanner.Api | sed -n 's/^ApiKey = //p')
curl localhost:5080/api/vehicles -H "X-Api-Key: $ApiKey" -H "Content-Type: application/json" -d '{"registrationNumber":"QQQ001","make":"Volvo","model":"V70","modelYear":2012}'
dotnet run --project src/ObdScanner.Simulator -- send 1
curl localhost:5080/api/vehicles/1/sessions
```

`1` is the `id` in the answer when the car was added.

## API

| Endpoint | What it does |
|---|---|
| `POST /api/vehicles` | Adds a car. |
| `GET /api/vehicles` | Lists all cars. |
| `POST /api/sessions` | Receives a whole session. 201 the first time, 200 if it is already saved. |
| `GET /api/vehicles/{id}/sessions` | Lists the sessions of a car, newest first. |
| `GET /api/sessions/{id}` | Shows one session with all its measurements. |

POST requires the header `X-Api-Key`. Errors are returned as ProblemDetails.

## Tests

```bash
dotnet test
```

Docker must be running. GitHub Actions runs the same tests on every push and pull request.

- **Protocol:** the example replies, limit values, and broken or cut off replies.
- **Simulator:** a real TCP connection on a free port, including commands split over several packets. The `flaky`
  scenario uses a random seed, so its problems come in the same order every time.
- **API:** a real PostgreSQL in Docker through Testcontainers, including two identical requests at the same time.
- **Full chain:** from the simulator to the database, with the fault codes P0300 and P0133.

## Not done

- Testing with a real ELM327 adapter and a real car.
- The ESP32 code.
- Replies with several lines, which cars send when they have three or more fault codes or when more than one
  control unit answers. They are reported as not supported, never as wrong codes.
- Fault codes from older cars without CAN.
- Protection for reading: GET requests need no API key, and the API only listens on localhost over HTTP. Both must
  change before it can be reached from outside.
- A web page, login, cloud hosting and clearing fault codes.
