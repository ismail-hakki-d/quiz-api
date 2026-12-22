# Stage 1: Build and publish (.NET 10 LTS SDK)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy solution and project files first for Docker layer caching
COPY QuizPulse.sln ./
COPY src/QuizPulse.Api/QuizPulse.Api.csproj src/QuizPulse.Api/
RUN dotnet restore src/QuizPulse.Api/QuizPulse.Api.csproj

# Copy source code and publish release artifacts
COPY src/ src/
RUN dotnet publish src/QuizPulse.Api/QuizPulse.Api.csproj \
    -c Release \
    -o /app/publish \
    /p:UseAppHost=false

# Stage 2: Minimal runtime image (.NET 10 ASP.NET Core Runtime)
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# Render and container platforms route traffic to ASPNETCORE_URLS / PORT
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

COPY --from=build /app/publish ./

# Run as non-root built-in .NET app user for container security
USER $APP_UID

ENTRYPOINT ["dotnet", "QuizPulse.Api.dll"]
