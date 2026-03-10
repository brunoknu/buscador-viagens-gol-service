using BuscadorViagens.Service.GOL.Application.DTOs;
using BuscadorViagens.Service.GOL.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace BuscadorViagens.Service.GOL.Controllers;

[ApiController]
[Route("api/gol/flights")]
public class GolFlightsController : ControllerBase
{
    private readonly IFlightSearchService _flightService;

    public GolFlightsController(IFlightSearchService flightService)
    {
        _flightService = flightService;
    }

    [HttpPost("search")]
    public async Task<IActionResult> SearchFlights([FromBody] FlightSearchRequest request)
    {
        var flights = await _flightService.SearchFlightsAsync(request);

        return Ok(flights);
    }
}