using Microsoft.EntityFrameworkCore;
using ObdScanner.Api.Data;

namespace ObdScanner.Api;

public static class VehicleEndpoints
{
    public static void MapVehicleEndpoints(this WebApplication app)
    {
        app.MapPost("/api/vehicles", CreateAsync);
        app.MapGet("/api/vehicles", GetAllAsync);
    }

    private static async Task<IResult> CreateAsync(CreateVehicleRequest request, ObdDbContext db)
    {
        var vehicle = new Vehicle
        {
            // "qqq 001" and "QQQ001" are the same car.
            RegistrationNumber = request.RegistrationNumber!.Replace(" ", "").ToUpperInvariant(),
            Make = request.Make!,
            Model = request.Model!,
            ModelYear = request.ModelYear!.Value
        };
        db.Vehicles.Add(vehicle);

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException e) when (ObdDbContext.IsDuplicate(e))
        {
            return Results.Problem("A vehicle with this registration number already exists.",
                statusCode: StatusCodes.Status409Conflict);
        }

        return Results.Created((string?)null, new VehicleResponse(
            vehicle.Id, vehicle.RegistrationNumber, vehicle.Make, vehicle.Model, vehicle.ModelYear));
    }

    private static async Task<List<VehicleResponse>> GetAllAsync(ObdDbContext db) =>
        await db.Vehicles
            .OrderBy(vehicle => vehicle.RegistrationNumber)
            .Select(vehicle => new VehicleResponse(
                vehicle.Id, vehicle.RegistrationNumber, vehicle.Make, vehicle.Model, vehicle.ModelYear))
            .ToListAsync();
}
