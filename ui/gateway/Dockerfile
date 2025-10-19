# Multi-stage build para UI Gateway

FROM golang:1.21-alpine AS builder

WORKDIR /app

# Archivos de módulo
COPY ui/gateway/go.mod ui/gateway/go.sum* ./

# Módulo local de contratos (Protobuf)
COPY contracts/gen/go /contracts/gen/go

# Dependencias
RUN go mod download

# Código fuente
COPY ui/gateway/*.go ./

# Build
RUN CGO_ENABLED=0 GOOS=linux go build -a -installsuffix cgo -o ui-gateway .

# Runtime stage
FROM alpine:latest

RUN apk --no-cache add ca-certificates

WORKDIR /root/

# Binary
COPY --from=builder /app/ui-gateway .

# Exponer puertos
EXPOSE 8765

# Health check
HEALTHCHECK --interval=30s --timeout=3s --start-period=5s --retries=3 \
  CMD wget --no-verbose --tries=1 --spider http://localhost:8765/health || exit 1

# Run
CMD ["./ui-gateway"]
