FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /source
COPY src/Dayline.Domain/Dayline.Domain.csproj src/Dayline.Domain/
COPY src/Dayline.Infrastructure/Dayline.Infrastructure.csproj src/Dayline.Infrastructure/
COPY src/Dayline.Api/Dayline.Api.csproj src/Dayline.Api/
RUN dotnet restore src/Dayline.Api/Dayline.Api.csproj

COPY src/ src/
RUN dotnet publish src/Dayline.Api/Dayline.Api.csproj -c Release --no-restore -o /out -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /out/ ./
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "Dayline.Api.dll"]
