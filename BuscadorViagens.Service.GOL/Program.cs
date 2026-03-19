using BuscadorViagens.Service.GOL.Application.Interfaces;
using BuscadorViagens.Service.GOL.Infrastructure.Crawlers;
using BuscadorViagens.Service.GOL.Infrastructure.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

builder.Services.Configure<GolApiOptions>(
    builder.Configuration.GetSection(GolApiOptions.SectionName));

builder.Services.AddHttpClient<IFlightSearchService, GolCrawlerService>();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();

app.UseCors("AllowAll");

app.UseSwagger();
app.UseSwaggerUI();

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();