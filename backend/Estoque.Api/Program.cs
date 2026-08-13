using Estoque.Api.Data;
using Microsoft.EntityFrameworkCore;
using Estoque.Api.Endpoints;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<EstoqueDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Postgres")));

builder.Services.AddOpenApi();

const string PoliticaCors = "AngularApp";

builder.Services.AddCors(options =>
{
    options.AddPolicy(PoliticaCors, policy =>
        policy.WithOrigins(builder.Configuration.GetSection("Cors:OrigensPermitidas").Get<string[]>()!)
              .AllowAnyHeader()
              .AllowAnyMethod());
});

var app = builder.Build();

app.UseCors(PoliticaCors);

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "v1"));
}

app.UseHttpsRedirection();
app.MapProdutoEndpoints();

app.Run();