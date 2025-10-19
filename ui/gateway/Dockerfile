FROM python:3.11-slim

WORKDIR /app

# Install system dependencies
RUN apt-get update && apt-get install -y \
    gcc \
    && rm -rf /var/lib/apt/lists/*

# Copy requirements and install Python dependencies
COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt

# Copy application code
COPY auth.py .
COPY nexus_gateway.py .

# Environment variables with defaults
ENV NATS_URL=nats://nats:4222
ENV REDIS_URL=redis://redis:6379
ENV WS_PORT=8765
ENV HTTP_PORT=8766
ENV JWT_SECRET=""

# Expose ports
EXPOSE 8765 8766

# Health check
HEALTHCHECK --interval=30s --timeout=5s --start-period=10s --retries=3 \
  CMD python -c "import urllib.request; urllib.request.urlopen('http://localhost:8766/health')" || exit 1

# Run the gateway
CMD ["python", "-u", "nexus_gateway.py"]
