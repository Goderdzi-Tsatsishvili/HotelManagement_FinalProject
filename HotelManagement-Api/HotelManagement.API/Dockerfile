FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
USER root
WORKDIR /app
EXPOSE 8080

RUN apt-get update && apt-get install -y curl && rm -rf /var/lib/apt/lists/*

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["HotelManagement-Api/HotelManagement.API/HotelManagement.API.csproj", "HotelManagement.API/"]
COPY ["HotelManagement-Api/HotelManagement.Application/HotelManagement.Application.csproj", "HotelManagement.Application/"]
COPY ["HotelManagement-Api/HotelManagement.Domain/HotelManagement.Domain.csproj", "HotelManagement.Domain/"]
COPY ["HotelManagement-Api/HotelManagement.Infrastructure/HotelManagement.Infrastructure.csproj", "HotelManagement.Infrastructure/"]
RUN dotnet restore "./HotelManagement.API/HotelManagement.API.csproj"

COPY ["HotelManagement-Api/HotelManagement.API/", "HotelManagement.API/"]
COPY ["HotelManagement-Api/HotelManagement.Application/", "HotelManagement.Application/"]
COPY ["HotelManagement-Api/HotelManagement.Domain/", "HotelManagement.Domain/"]
COPY ["HotelManagement-Api/HotelManagement.Infrastructure/", "HotelManagement.Infrastructure/"]

WORKDIR "/src/HotelManagement.API"
RUN dotnet build "./HotelManagement.API.csproj" -c $BUILD_CONFIGURATION -o /app/build


FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./HotelManagement.API.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "HotelManagement.API.dll"]