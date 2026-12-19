using PizzaAgent.Api.Configuration;
using PizzaAgent.Api.Infrastructure.Http;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.AddApiConventions();
builder.Services.AddApiDocumentation();
builder.Services.AddDatabase();

WebApplication app = builder.Build();

app.UseApiConventions();
app.MapApiDocumentation();

await app.RunAsync();
