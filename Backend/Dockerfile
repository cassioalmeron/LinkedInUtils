# Use Python 3.11 slim image
FROM python:3.11-slim

# Set working directory
WORKDIR /app

# Install system dependencies for health checks, Selenium, and Chrome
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

# Note: ChromeDriver is automatically managed by Selenium Manager (Selenium 4.6+)
# It will download the correct version matching the installed Chrome browser

# Set environment variable for Python unbuffered output
ENV PYTHONUNBUFFERED=1

# Copy all application code (required for pyproject.toml with packages)
COPY . .

# Install Python dependencies from pyproject.toml
RUN pip install --no-cache-dir .

# Create logs directory with appropriate permissions
RUN mkdir -p logs && chmod 755 logs

# ARG for configurable API port (default 8000)
ARG API_PORT=8000

# Expose the API port using ARG
EXPOSE ${API_PORT}

# Health check using ARG
HEALTHCHECK --interval=30s --timeout=10s --retries=3 --start-period=40s \
    CMD curl -f http://localhost:${API_PORT}/health || exit 1

# Run the application
CMD ["python", "main.py"]
