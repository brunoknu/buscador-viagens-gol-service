# Buscador de Viagens - Serviço GOL

Microserviço responsável por buscar voos da companhia aérea **GOL** dentro de um sistema de busca de passagens.

## Tecnologias

- .NET
- ASP.NET Core Web API
- Swagger
- C#

## Endpoint

POST /api/gol/flights/search

### Exemplo de requisição

{
  "origin": "GIG",
  "destination": "GRU",
  "departureDate": "2026-04-10T00:00:00",
  "adults": 1
}

### Exemplo de resposta

[
  {
    "flightNumber": "G3 1234",
    "origin": "GIG",
    "destination": "GRU",
    "departureTime": "2026-04-10T08:00:00",
    "arrivalTime": "2026-04-10T10:00:00",
    "price": 520.9,
    "airline": "GOL",
    "currency": "BRL"
  }
]

## Como executar

dotnet run

Depois acessar no navegador:

http://localhost:5031/swagger

## Autor

Bruno Oliveira  
https://github.com/brunoknu
