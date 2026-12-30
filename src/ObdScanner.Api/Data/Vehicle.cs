namespace ObdScanner.Api.Data;

public class Vehicle
{
    public int Id { get; set; }
    public required string RegistrationNumber { get; set; }
    public required string Make { get; set; }
    public required string Model { get; set; }
    public int ModelYear { get; set; }
}
