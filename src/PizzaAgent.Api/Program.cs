using PizzaAgent.Api.Configuration;
using PizzaAgent.Api.Features;
using PizzaAgent.Api.Infrastructure.Http;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.AddApiConventions();
builder.Services.AddApiDocumentation();
builder.Services.AddDatabase();
builder.Services.AddFeatures();
builder.Services.AddAgent();

WebApplication app = builder.Build();

app.UseApiConventions();
app.MapApiDocumentation();
app.MapFeatures();

await app.RunAsync();
