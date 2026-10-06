# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first so the package layer is cached
COPY LinkedInUtils.sln ./
COPY LinkedInUtils.Api/LinkedInUtils.Api.csproj LinkedInUtils.Api/
COPY LinkedInUtils.Core/LinkedInUtils.Core.csproj LinkedInUtils.Core/
COPY LinkedInUtils.Tests/LinkedInUtils.Tests.csproj LinkedInUtils.Tests/
RUN dotnet restore LinkedInUtils.Api/LinkedInUtils.Api.csproj

COPY . .
RUN dotnet publish LinkedInUtils.Api/LinkedInUtils.Api.csproj -c Release -o /app/publish --no-restore

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app

# System dependencies for health checks and Chrome (used by Selenium)
RUN apt-get update && apt-get install -y \
    curl \
    wget \
    gnupg \
    unzip \
    && wget -q -O - https://dl-ssl.google.com/linux/linux_signing_key.pub | gpg --dearmor -o /usr/share/keyrings/google-chrome.gpg \
    && echo "deb [arch=amd64 signed-by=/usr/share/keyrings/google-chrome.gpg] http://dl.google.com/linux/chrome/deb/ stable main" > /etc/apt/sources.list.d/google-chrome.list \
    && apt-get update \
    && apt-get install -y google-chrome-stable \
    && rm -rf /var/lib/apt/lists/*

# Note: ChromeDriver is automatically managed by Selenium Manager (bundled with Selenium.WebDriver)
# It downloads the driver matching the installed Chrome browser at runtime

COPY --from=build /app/publish .

# Logs are written to /app/logs (mounted as the backend-logs volume)
RUN mkdir -p logs && chmod 755 logs

# ARG for configurable API port (default 8000)
ARG API_PORT=8000

EXPOSE ${API_PORT}

HEALTHCHECK --interval=30s --timeout=10s --retries=3 --start-period=40s \
    CMD curl -f http://localhost:${API_PORT}/api/health || exit 1

ENTRYPOINT ["dotnet", "LinkedInUtils.Api.dll"]
