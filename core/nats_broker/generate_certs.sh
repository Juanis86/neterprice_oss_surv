#!/bin/bash
# Generate mTLS certificates for NATS
# =====================================

set -e

CERT_DIR="./certs"
mkdir -p "$CERT_DIR"

cd "$CERT_DIR"

echo "🔐 Generating NATS mTLS Certificates..."

# CA (Certificate Authority)
echo "1️⃣  Generating CA..."
openssl genrsa -out ca-key.pem 4096
openssl req -new -x509 -days 3650 -key ca-key.pem -out ca-cert.pem \
    -subj "/C=US/ST=CA/L=SF/O=Sentinel/OU=Security/CN=Sentinel-CA"

# Server certificate
echo "2️⃣  Generating Server Certificate..."
openssl genrsa -out server-key.pem 4096
openssl req -new -key server-key.pem -out server.csr \
    -subj "/C=US/ST=CA/L=SF/O=Sentinel/OU=Edge/CN=nats-server"

# Sign server cert with CA
openssl x509 -req -days 3650 -in server.csr -CA ca-cert.pem -CAkey ca-key.pem \
    -CAcreateserial -out server-cert.pem

# Client certificate (for edge nodes)
echo "3️⃣  Generating Client Certificate (Edge)..."
openssl genrsa -out client-key.pem 4096
openssl req -new -key client-key.pem -out client.csr \
    -subj "/C=US/ST=CA/L=SF/O=Sentinel/OU=Edge/CN=edge-client"

# Sign client cert with CA
openssl x509 -req -days 3650 -in client.csr -CA ca-cert.pem -CAkey ca-key.pem \
    -CAcreateserial -out client-cert.pem

# Cleanup CSRs
rm -f server.csr client.csr

# Set permissions
chmod 600 *-key.pem
chmod 644 *-cert.pem

echo "✅ Certificates generated:"
ls -lh

echo ""
echo "📋 To use with NATS:"
echo "  - CA:     ca-cert.pem"
echo "  - Server: server-cert.pem + server-key.pem"
echo "  - Client: client-cert.pem + client-key.pem"
echo ""
echo "⚠️  IMPORTANT: Keep *-key.pem files secure!"
