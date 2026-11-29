# Build stage
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

COPY ["ECommerce.Domain/ECommerce.Domain.csproj", "ECommerce.Domain/"]
COPY ["ECommerce.Application/ECommerce.Application.csproj", "ECommerce.Application/"]
COPY ["ECommerce.Infrastructure/ECommerce.Infrastructure.csproj", "ECommerce.Infrastructure/"]
COPY ["ECommerce.API/ECommerce.API.csproj", "ECommerce.API/"]
RUN dotnet restore "ECommerce.API/ECommerce.API.csproj"

COPY . .
WORKDIR /src/ECommerce.API
RUN dotnet publish "ECommerce.API.csproj" --configuration Release --no-restore --output /app/publish /p:UseAppHost=false

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080
ENV HOME=/home/app
RUN mkdir -p "$HOME/.aspnet/DataProtection-Keys" /app/App_Data/product-images \
    && chown -R "$APP_UID:$APP_UID" "$HOME/.aspnet" /app/App_Data
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "ECommerce.API.dll"]
