using BuscadorViagens.Service.GOL.Application.DTOs;
using BuscadorViagens.Service.GOL.Domain.Entities;

namespace BuscadorViagens.Service.GOL.Application.Interfaces;

public interface IFlightSearchService
{
    Task<List<Flight>> SearchFlightsAsync(FlightSearchRequest request);
}