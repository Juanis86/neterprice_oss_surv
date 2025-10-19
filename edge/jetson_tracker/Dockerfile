# Build stage
FROM rust:1.75 AS builder

WORKDIR /build

# Install dependencies
RUN apt-get update && apt-get install -y \
    pkg-config \
    protobuf-compiler \
    && rm -rf /var/lib/apt/lists/*

# Copy workspace files
COPY ../Cargo.toml ./Cargo.toml
COPY ../pkg ./pkg

# Copy source
COPY . ./jetson_tracker

# Build release
WORKDIR /build/jetson_tracker
RUN cargo build --release

# Runtime stage
FROM debian:bookworm-slim

WORKDIR /app

# Copy binary from builder
COPY --from=builder /build/jetson_tracker/target/release/jetson_tracker .

ENTRYPOINT ["./jetson_tracker"]
