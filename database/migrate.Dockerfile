# One-shot image: applies the EF Core migrations and exits.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo
COPY .config/ .config/
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/PizzaAgent.Api/PizzaAgent.Api.csproj src/PizzaAgent.Api/
RUN dotnet tool restore && dotnet restore src/PizzaAgent.Api
COPY src/ src/
# Building the bundle creates the DbContext but never connects.
RUN ConnectionStrings__Default="Host=design-time" \
    dotnet ef migrations bundle --project src/PizzaAgent.Api --output /out/migrate

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out/migrate .
USER $APP_UID
ENTRYPOINT ["./migrate"]
