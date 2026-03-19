using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using BuscadorViagens.Service.GOL.Application.DTOs;
using BuscadorViagens.Service.GOL.Application.Interfaces;
using BuscadorViagens.Service.GOL.Domain.Entities;
using BuscadorViagens.Service.GOL.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace BuscadorViagens.Service.GOL.Infrastructure.Crawlers;

public class GolCrawlerService : IFlightSearchService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<GolCrawlerService> _logger;
    private readonly GolApiOptions _options;
    private readonly IWebHostEnvironment _environment;

    public GolCrawlerService(
        HttpClient httpClient,
        ILogger<GolCrawlerService> logger,
        IOptions<GolApiOptions> options,
        IWebHostEnvironment environment)
    {
        _httpClient = httpClient;
        _logger = logger;
        _options = options.Value;
        _environment = environment;

        _httpClient.BaseAddress = new Uri(_options.BaseUrl);
        _httpClient.DefaultRequestHeaders.Accept.Clear();
        _httpClient.DefaultRequestHeaders.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/json"));
    }

    public async Task<List<Flight>> SearchFlightsAsync(FlightSearchRequest request)
    {
        var payload = BuildPayload(request);

        using var message = new HttpRequestMessage(HttpMethod.Post, _options.FlightsPath);
        message.Content = new StringContent(
            JsonSerializer.Serialize(payload),
            Encoding.UTF8,
            "application/json");

        message.Headers.TryAddWithoutValidation("accept", "application/json");
        message.Headers.TryAddWithoutValidation("origin", _options.OriginHeader);
        message.Headers.TryAddWithoutValidation("referer", _options.RefererHeader);
        message.Headers.TryAddWithoutValidation("user-agent", _options.UserAgent);

        if (!string.IsNullOrWhiteSpace(_options.AuthorizationBearer))
            message.Headers.TryAddWithoutValidation("authorization", $"Bearer {_options.AuthorizationBearer}");

        if (!string.IsNullOrWhiteSpace(_options.CookieHeader))
            message.Headers.TryAddWithoutValidation("cookie", _options.CookieHeader);

        if (!string.IsNullOrWhiteSpace(_options.XJSessionId))
            message.Headers.TryAddWithoutValidation("x-jsessionid", _options.XJSessionId);

        if (!string.IsNullOrWhiteSpace(_options.XSabreCookieEncoded))
            message.Headers.TryAddWithoutValidation("x-sabre-cookie-encoded", _options.XSabreCookieEncoded);

        _logger.LogInformation(
            "Consultando GOL real: {Origin} -> {Destination} em {Date}",
            request.Origin,
            request.Destination,
            request.DepartureDate.ToString("yyyy-MM-dd"));

        using var response = await _httpClient.SendAsync(message);
        var rawJson = await response.Content.ReadAsStringAsync();

        await SaveRawResponseAsync(rawJson);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Erro GOL: {StatusCode}. Body: {Body}", (int)response.StatusCode, rawJson);
            throw new HttpRequestException($"Falha ao consultar a GOL. Status {(int)response.StatusCode}");
        }

        var flights = ParseFlights(rawJson, request);

        _logger.LogInformation("Voos encontrados: {Count}", flights.Count);

        return flights;
    }

    private static object BuildPayload(FlightSearchRequest request)
    {
        var itineraryParts = new List<object>
        {
            new
            {
                from = new
                {
                    code = request.Origin,
                    useNearbyLocations = false
                },
                to = new
                {
                    code = request.Destination,
                    useNearbyLocations = false
                },
                departureDate = request.DepartureDate.ToString("yyyy-MM-dd")
            }
        };

        if (request.ReturnDate.HasValue)
        {
            itineraryParts.Add(new
            {
                from = new
                {
                    code = request.Destination,
                    useNearbyLocations = false
                },
                to = new
                {
                    code = request.Origin,
                    useNearbyLocations = false
                },
                departureDate = request.ReturnDate.Value.ToString("yyyy-MM-dd")
            });
        }

        return new
        {
            promocodebanner = false,
            destinationCountryToUSA = false,
            airSearch = new
            {
                cabinClass = (string?)null,
                currency = (string?)null,
                pointOfSale = "BR",
                awardBooking = false,
                searchType = "BRANDED",
                alertId = "",
                itineraryParts,
                originalItineraryParts = itineraryParts,
                passengers = new
                {
                    ADT = request.Adults,
                    CHD = 0,
                    INF = 0
                },
                preferredOperatingCarrier = (string?)null,
                promoCodes = Array.Empty<string>(),
                trendIndicator = (string?)null
            }
        };
    }

    private async Task SaveRawResponseAsync(string rawJson)
    {
        var folder = Path.Combine(_environment.ContentRootPath, "Logs");
        Directory.CreateDirectory(folder);

        var fileName = $"gol-response-{DateTime.Now:yyyyMMdd-HHmmss}.json";
        var filePath = Path.Combine(folder, fileName);

        await File.WriteAllTextAsync(filePath, rawJson);
        _logger.LogInformation("Resposta bruta salva em: {Path}", filePath);
    }

    private List<Flight> ParseFlights(string rawJson, FlightSearchRequest request)
    {
        var flights = new List<Flight>();

        using var doc = JsonDocument.Parse(rawJson);

        if (!doc.RootElement.TryGetProperty("response", out var responseNode))
            return flights;

        if (!responseNode.TryGetProperty("airSearchResults", out var airSearchResults))
            return flights;

        var priceByHash = BuildPriceMap(airSearchResults);

        if (!airSearchResults.TryGetProperty("brandedResults", out var brandedResults))
            return flights;

        if (!brandedResults.TryGetProperty("itineraryPartBrands", out var itineraryPartBrands))
            return flights;

        if (itineraryPartBrands.ValueKind != JsonValueKind.Array)
            return flights;

        foreach (var legArray in itineraryPartBrands.EnumerateArray())
        {
            if (legArray.ValueKind != JsonValueKind.Array)
                continue;

            foreach (var item in legArray.EnumerateArray())
            {
                var flight = TryMapItineraryPart(item, priceByHash, request);
                if (flight != null)
                    flights.Add(flight);
            }
        }

        return flights
            .GroupBy(f => $"{f.FlightNumber}|{f.DepartureTime:o}|{f.ArrivalTime:o}|{f.Price}")
            .Select(g => g.First())
            .ToList();
    }

    private Dictionary<long, decimal> BuildPriceMap(JsonElement airSearchResults)
    {
        var map = new Dictionary<long, decimal>();

        if (!airSearchResults.TryGetProperty("unbundledOffers", out var unbundledOffers))
            return map;

        if (unbundledOffers.ValueKind != JsonValueKind.Array)
            return map;

        foreach (var legArray in unbundledOffers.EnumerateArray())
        {
            if (legArray.ValueKind != JsonValueKind.Array)
                continue;

            foreach (var offer in legArray.EnumerateArray())
            {
                var hash = TryGetLongDeep(offer, "shoppingBasketHashCode");
                var price =
                    TryGetDecimalDeep(offer, "totalAmount") ??
                    TryGetDecimalDeep(offer, "price") ??
                    TryGetDecimalDeep(offer, "amount") ??
                    TryGetDecimalDeep(offer, "total") ??
                    TryGetDecimalDeep(offer, "fareAmount");

                if (hash.HasValue && price.HasValue && !map.ContainsKey(hash.Value))
                    map[hash.Value] = price.Value;
            }
        }

        return map;
    }

    private Flight? TryMapItineraryPart(
        JsonElement item,
        Dictionary<long, decimal> priceByHash,
        FlightSearchRequest request)
    {
        if (!item.TryGetProperty("itineraryPart", out var itineraryPart))
            return null;

        if (!itineraryPart.TryGetProperty("segments", out var segments) ||
            segments.ValueKind != JsonValueKind.Array ||
            segments.GetArrayLength() == 0)
            return null;

        var firstSegment = segments[0];
        var lastSegment = segments[segments.GetArrayLength() - 1];

        var flightNumber =
            TryGetStringDeep(firstSegment, "flightNumber") ??
            TryGetStringDeep(firstSegment, "marketingFlightNumber") ??
            BuildFlightNumberFromSegment(firstSegment);

        var origin =
            TryGetStringDeep(firstSegment, "origin") ??
            TryGetStringDeep(firstSegment, "departureAirport") ??
            TryGetStringDeep(firstSegment, "departureAirportCode") ??
            request.Origin;

        var destination =
            TryGetStringDeep(lastSegment, "destination") ??
            TryGetStringDeep(lastSegment, "arrivalAirport") ??
            TryGetStringDeep(lastSegment, "arrivalAirportCode") ??
            request.Destination;

        var departureTime =
            TryGetDateTimeDeep(firstSegment, "departureDateTime") ??
            TryGetDateTimeDeep(firstSegment, "departure") ??
            request.DepartureDate;

        var arrivalTime =
            TryGetDateTimeDeep(lastSegment, "arrivalDateTime") ??
            TryGetDateTimeDeep(lastSegment, "arrival") ??
            request.DepartureDate.AddHours(2);

        decimal? price = null;

        if (item.TryGetProperty("brandOffers", out var brandOffers) &&
            brandOffers.ValueKind == JsonValueKind.Array)
        {
            foreach (var brandOffer in brandOffers.EnumerateArray())
            {
                var hash = TryGetLongDeep(brandOffer, "shoppingBasketHashCode");
                if (hash.HasValue && priceByHash.TryGetValue(hash.Value, out var mappedPrice))
                {
                    price = mappedPrice;
                    break;
                }

                price =
                    TryGetDecimalDeep(brandOffer, "totalAmount") ??
                    TryGetDecimalDeep(brandOffer, "price") ??
                    TryGetDecimalDeep(brandOffer, "amount");

                if (price.HasValue)
                    break;
            }
        }

        if (!price.HasValue)
        {
            var hashFromItem = TryGetLongDeep(item, "shoppingBasketHashCode");
            if (hashFromItem.HasValue && priceByHash.TryGetValue(hashFromItem.Value, out var mapped))
                price = mapped;
        }

        if (!price.HasValue)
            price = 0m;

        return new Flight
        {
            FlightNumber = flightNumber,
            Origin = origin,
            Destination = destination,
            DepartureTime = departureTime,
            ArrivalTime = arrivalTime,
            Price = price.Value,
            Airline = "GOL",
            Currency = "BRL"
        };
    }

    private string BuildFlightNumberFromSegment(JsonElement segment)
    {
        var carrier =
            TryGetStringDeep(segment, "marketingCarrier") ??
            TryGetStringDeep(segment, "carrier") ??
            "G3";

        var number =
            TryGetStringDeep(segment, "flightNumber") ??
            TryGetStringDeep(segment, "number") ??
            string.Empty;

        return string.IsNullOrWhiteSpace(number) ? carrier : $"{carrier} {number}";
    }

    private string? TryGetStringDeep(JsonElement element, string propertyName)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in element.EnumerateObject())
            {
                if (string.Equals(prop.Name, propertyName, StringComparison.OrdinalIgnoreCase))
                {
                    if (prop.Value.ValueKind == JsonValueKind.String)
                        return prop.Value.GetString();

                    return prop.Value.GetRawText();
                }

                var nested = TryGetStringDeep(prop.Value, propertyName);
                if (!string.IsNullOrWhiteSpace(nested))
                    return nested;
            }
        }

        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                var nested = TryGetStringDeep(item, propertyName);
                if (!string.IsNullOrWhiteSpace(nested))
                    return nested;
            }
        }

        return null;
    }

    private long? TryGetLongDeep(JsonElement element, string propertyName)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in element.EnumerateObject())
            {
                if (string.Equals(prop.Name, propertyName, StringComparison.OrdinalIgnoreCase))
                {
                    if (prop.Value.ValueKind == JsonValueKind.Number &&
                        prop.Value.TryGetInt64(out var number))
                        return number;

                    if (prop.Value.ValueKind == JsonValueKind.String &&
                        long.TryParse(prop.Value.GetString(), out var parsed))
                        return parsed;
                }

                var nested = TryGetLongDeep(prop.Value, propertyName);
                if (nested.HasValue)
                    return nested;
            }
        }

        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                var nested = TryGetLongDeep(item, propertyName);
                if (nested.HasValue)
                    return nested;
            }
        }

        return null;
    }

    private decimal? TryGetDecimalDeep(JsonElement element, string propertyName)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in element.EnumerateObject())
            {
                if (string.Equals(prop.Name, propertyName, StringComparison.OrdinalIgnoreCase))
                {
                    if (prop.Value.ValueKind == JsonValueKind.Number &&
                        prop.Value.TryGetDecimal(out var number))
                        return number;

                    if (prop.Value.ValueKind == JsonValueKind.String &&
                        decimal.TryParse(prop.Value.GetString(), out var parsed))
                        return parsed;
                }

                var nested = TryGetDecimalDeep(prop.Value, propertyName);
                if (nested.HasValue)
                    return nested;
            }
        }

        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                var nested = TryGetDecimalDeep(item, propertyName);
                if (nested.HasValue)
                    return nested;
            }
        }

        return null;
    }

    private DateTime? TryGetDateTimeDeep(JsonElement element, string propertyName)
    {
        var text = TryGetStringDeep(element, propertyName);

        if (string.IsNullOrWhiteSpace(text))
            return null;

        if (DateTime.TryParse(text, out var parsed))
            return parsed;

        return null;
    }
}