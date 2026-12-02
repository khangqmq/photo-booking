# Giai đoạn 1: Build ứng dụng
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /src

# Copy file dự án trước để tận dụng Docker cache
COPY src/Api/PhotoBooking.Api.csproj src/Api/

RUN dotnet restore src/Api/PhotoBooking.Api.csproj

# Copy mã nguồn API
COPY src/Api/ src/Api/

# Publish phiên bản Release
RUN dotnet publish src/Api/PhotoBooking.Api.csproj \
    -c Release \
    -o /app/publish \
    --no-restore \
    /p:UseAppHost=false


# Giai đoạn 2: Chạy ứng dụng
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final

WORKDIR /app

COPY --from=build /app/publish .
RUN mkdir -p /home/app/.aspnet/DataProtection-Keys && chown "$APP_UID" /home/app/.aspnet/DataProtection-Keys

# Không chạy ứng dụng bằng tài khoản root
USER $APP_UID

# API lắng nghe cổng 8080 trong container
ENV ASPNETCORE_HTTP_PORTS=8080

EXPOSE 8080

ENTRYPOINT ["dotnet", "PhotoBooking.Api.dll"]
