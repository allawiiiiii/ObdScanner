using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using ObdScanner.Api.Data;

namespace ObdScanner.Api;

public static class SessionEndpoints
{
    // An Expression can be translated to SQL, so the database counts the
    // measurements instead of sending all of them to the API.
    private static readonly Expression<Func<Session, SessionSummaryResponse>> ToSummary = session =>
        new SessionSummaryResponse(
            session.Id, session.VehicleId, session.ReceivedAt, session.FaultCodes, session.Measurements.Count);

    public static void MapSessionEndpoints(this WebApplication app)
    {
        app.MapPost("/api/sessions", CreateAsync);
        app.MapGet("/api/sessions/{id:guid}", GetAsync);
        app.MapGet("/api/vehicles/{id:int}/sessions", GetForVehicleAsync);
    }

    private static async Task<IResult> CreateAsync(CreateSessionRequest request, ObdDbContext db)
    {
        if (!await db.Vehicles.AnyAsync(vehicle => vehicle.Id == request.VehicleId))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(request.VehicleId)] = ["There is no vehicle with this id."]
            });
        }

        var session = new Session
        {
            Id = request.SessionId!.Value,
            VehicleId = request.VehicleId!.Value,
            ReceivedAt = DateTimeOffset.UtcNow,
            FaultCodes = request.FaultCodes!,
            Measurements = request.Measurements!.Select(measurement => new Measurement
            {
                SequenceNumber = measurement.SequenceNumber!.Value,
                ElapsedMs = measurement.ElapsedMs!.Value,
                Rpm = measurement.Rpm,
                Speed = measurement.Speed,
                CoolantTemperature = measurement.CoolantTemperature,
                Voltage = measurement.Voltage
            }).ToList()
        };
        db.Sessions.Add(session);

        // There is no "does it exist?" check first: two requests at the same time could both
        // get "no". Instead both try to save, and the primary key lets only one of them through.
        // SaveChanges is one transaction, so a session is never saved without its measurements.
        var isNew = true;
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException e) when (ObdDbContext.IsDuplicate(e))
        {
            isNew = false;
        }

        // A duplicate is not an error: the ESP32 only needs to know that the session is saved.
        var summary = await db.Sessions.Where(s => s.Id == session.Id).Select(ToSummary).SingleAsync();
        return isNew
            ? Results.Created($"/api/sessions/{session.Id}", summary)
            : Results.Ok(summary);
    }

    private static async Task<IResult> GetAsync(Guid id, ObdDbContext db)
    {
        var session = await db.Sessions
            .AsNoTracking()
            .Include(s => s.Measurements.OrderBy(measurement => measurement.SequenceNumber))
            .SingleOrDefaultAsync(s => s.Id == id);

        if (session is null)
            return Results.Problem("There is no session with this id.", statusCode: StatusCodes.Status404NotFound);

        var measurements = session.Measurements
            .Select(m => new MeasurementResponse(
                m.SequenceNumber, m.ElapsedMs, m.Rpm, m.Speed, m.CoolantTemperature, m.Voltage))
            .ToList();

        return Results.Ok(new SessionResponse(
            session.Id, session.VehicleId, session.ReceivedAt, session.FaultCodes, measurements));
    }

    private static async Task<IResult> GetForVehicleAsync(int id, ObdDbContext db)
    {
        if (!await db.Vehicles.AnyAsync(vehicle => vehicle.Id == id))
            return Results.Problem("There is no vehicle with this id.", statusCode: StatusCodes.Status404NotFound);

        var sessions = await db.Sessions
            .Where(session => session.VehicleId == id)
            .OrderByDescending(session => session.ReceivedAt)
            .Select(ToSummary)
            .ToListAsync();

        return Results.Ok(sessions);
    }
}
