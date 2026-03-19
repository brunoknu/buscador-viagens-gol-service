namespace BuscadorViagens.Service.GOL.Domain.Entities;

public class Flight
{
    public string FlightNumber { get; set; } = string.Empty;
    public string Origin { get; set; } = string.Empty;
    public string Destination { get; set; } = string.Empty;
    public DateTime DepartureTime { get; set; }
    public DateTime ArrivalTime { get; set; }
    public decimal Price { get; set; }
    public string Airline { get; set; } = "GOL";
    public string Currency { get; set; } = "BRL";
}