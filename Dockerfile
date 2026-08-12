# Combined FastFood POS: API + Blazor WASM + SQLite
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY FastFoodPOS.API/FastFoodPOS.API.csproj FastFoodPOS.API/
COPY FastFoodPOS.Blazor/FastFoodPOS.Blazor.csproj FastFoodPOS.Blazor/
RUN dotnet restore FastFoodPOS.API/FastFoodPOS.API.csproj
RUN dotnet restore FastFoodPOS.Blazor/FastFoodPOS.Blazor.csproj

COPY FastFoodPOS.API/ FastFoodPOS.API/
COPY FastFoodPOS.Blazor/ FastFoodPOS.Blazor/

RUN dotnet publish FastFoodPOS.Blazor/FastFoodPOS.Blazor.csproj -c Release -o /blazor
RUN dotnet publish FastFoodPOS.API/FastFoodPOS.API.csproj -c Release -o /app/publish /p:UseAppHost=false

# Inject same-origin API base into Blazor settings
RUN printf '{\n  "ApiBaseUrl": ""\n}\n' > /blazor/wwwroot/appsettings.json \
 && mkdir -p /app/publish/wwwroot \
 && cp -r /blazor/wwwroot/. /app/publish/wwwroot/

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
ENV ConnectionStrings__DefaultConnection="Data Source=/data/fastfoodpos.db"
EXPOSE 8080
COPY --from=build /app/publish .
RUN mkdir -p /app/Uploads /app/Emails /data /app/wwwroot
VOLUME ["/data"]
ENTRYPOINT ["dotnet", "FastFoodPOS.API.dll"]
