using BuscadorViagens.Service.GOL.Application.DTOs;
using BuscadorViagens.Service.GOL.Application.Interfaces;
using BuscadorViagens.Service.GOL.Domain.Entities;

namespace BuscadorViagens.Service.GOL.Infrastructure.Crawlers;

public class GolCrawlerService : IFlightSearchService
{
    public async Task<List<Flight>> SearchFlightsAsync(FlightSearchRequest request)
    {
        var flights = new List<Flight>
        {
            new Flight
            {
                FlightNumber = "G3 1234",
                Origin = request.Origin,
                Destination = request.Destination,
                DepartureTime = request.DepartureDate.AddHours(8),
                ArrivalTime = request.DepartureDate.AddHours(10),
                Price = 520.90m
            }
        };

        return await Task.FromResult(flights);
    }
}