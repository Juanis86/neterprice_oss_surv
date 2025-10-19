# Build stage
FROM golang:1.21-alpine AS builder

WORKDIR /build

# Copy go mod files
COPY go.mod go.sum ./
RUN go mod download

# Copy source
COPY . .

# Build binary
RUN CGO_ENABLED=0 GOOS=linux go build -a -installsuffix cgo -o alert-engine ./cmd/alert-engine

# Runtime stage
FROM alpine:latest

RUN apk --no-cache add ca-certificates

WORKDIR /app

# Copy binary from builder
COPY --from=builder /build/alert-engine .

# Copy default config
COPY alert_config.yaml .

EXPOSE 8080

ENTRYPOINT ["./alert-engine"]
CMD ["-config", "alert_config.yaml"]
