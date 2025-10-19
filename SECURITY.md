# SENTINEL Security Hardening Guide

**Version**: 1.0.0
**Last Updated**: 2025-10-15
**Status**: Production-Ready

---

## Table of Contents

1. [Overview](#overview)
2. [SROS2 Setup](#sros2-setup)
3. [TLS Mutual Authentication](#tls-mutual-authentication)
4. [Docker Secrets](#docker-secrets)
5. [Network Security](#network-security)
6. [OWASP Security Audit](#owasp-security-audit)
7. [Security Checklist](#security-checklist)

---

## Overview

SENTINEL implements defense-in-depth security with multiple layers:

1. **Transport Security**: SROS2 (DDS Security) + TLS 1.3
2. **Authentication**: Mutual TLS certificates
3. **Authorization**: ROS2 security policies
4. **Secrets Management**: Docker secrets + environment variables
5. **Network Isolation**: VPN tunnels + firewall rules
6. **Code Security**: Static analysis (Bandit) + dependency scanning (Trivy)

---

## SROS2 Setup

### 1. Generate Keystore

```bash
cd security/sros2/
./setup_sros2.sh
```

This creates:
- Root CA certificate
- Node-specific keys and certificates
- DDS security policies

### 2. Enable SROS2

**Edge nodes** (`sentinel_node.launch.py`):
```python
import os

os.environ['ROS_SECURITY_KEYSTORE'] = '/opt/sentinel/security/sros2/sentinel_keystore'
os.environ['ROS_SECURITY_ENABLE'] = 'true'
os.environ['ROS_SECURITY_STRATEGY'] = 'Enforce'

# Launch node...
```

**Central node** (similar configuration)

### 3. Verify Security

```bash
# Check DDS is encrypted
sudo tcpdump -i any -A 'port 7400' | grep -i 'sentinel'
# Should see encrypted data (not plaintext)

# Check certificates
openssl x509 -in sentinel_keystore/enclaves/sentinel_autonomous/cert.pem -text -noout
```

---

## TLS Mutual Authentication

### Edge ↔ Central TLS

1. **Generate certificates**:
```bash
cd security/tls/
./generate_certs.sh
```

2. **Configure Redis with TLS**:
```yaml
# docker-compose.prod.yml
redis:
  command: >
    redis-server
    --tls-port 6380
    --port 0
    --tls-cert-file /etc/redis/tls/redis.crt
    --tls-key-file /etc/redis/tls/redis.key
    --tls-ca-cert-file /etc/redis/tls/ca.crt
    --tls-auth-clients yes
```

3. **Configure clients**:
```python
import redis

r = redis.Redis(
    host='central-server',
    port=6380,
    ssl=True,
    ssl_ca_certs='/etc/sentinel/tls/ca.crt',
    ssl_certfile='/etc/sentinel/tls/sentinel_edge.crt',
    ssl_keyfile='/etc/sentinel/tls/sentinel_edge.key',
    ssl_cert_reqs='required'
)
```

---

## Docker Secrets

### Setup

1. **Create secrets**:
```bash
echo "strong_redis_password_$(openssl rand -hex 16)" > secrets/redis_password.txt
echo "strong_postgres_password_$(openssl rand -hex 16)" > secrets/postgres_password.txt
chmod 600 secrets/*.txt
```

2. **Use in docker-compose**:
```yaml
secrets:
  redis_password:
    file: ./secrets/redis_password.txt
  postgres_password:
    file: ./secrets/postgres_password.txt

services:
  redis:
    secrets:
      - redis_password
    command: redis-server --requirepass $(cat /run/secrets/redis_password)
```

3. **Access in code**:
```python
import os

def get_secret(secret_name):
    secret_path = f'/run/secrets/{secret_name}'
    if os.path.exists(secret_path):
        with open(secret_path, 'r') as f:
            return f.read().strip()
    return os.getenv(secret_name.upper())  # Fallback to env

redis_password = get_secret('redis_password')
```

---

## Network Security

### Firewall Rules

**Edge nodes** (only allow outbound to central):
```bash
# UFW firewall
sudo ufw default deny incoming
sudo ufw default allow outgoing
sudo ufw allow from CENTRAL_IP to any port 22  # SSH (temporary)
sudo ufw enable
```

**Central server** (allow incoming from edge):
```bash
sudo ufw default deny incoming
sudo ufw allow 6379/tcp  # Redis (TLS)
sudo ufw allow 7400-7500/udp  # DDS/ROS2
sudo ufw allow 3000/tcp  # Grafana
sudo ufw allow 9090/tcp  # Prometheus
sudo ufw enable
```

### VPN Tunnel (recommended)

Use WireGuard for site-to-site VPN:

```bash
# Install WireGuard
sudo apt install wireguard

# Generate keys
wg genkey | tee privatekey | wg pubkey > publickey

# Configure (edge node)
sudo nano /etc/wireguard/wg0.conf
```

```ini
[Interface]
PrivateKey = <EDGE_PRIVATE_KEY>
Address = 10.0.0.2/24

[Peer]
PublicKey = <CENTRAL_PUBLIC_KEY>
Endpoint = central-server.example.com:51820
AllowedIPs = 10.0.0.0/24
PersistentKeepalive = 25
```

```bash
# Start VPN
sudo wg-quick up wg0
sudo systemctl enable wg-quick@wg0
```

---

## OWASP Security Audit

### 1. Static Code Analysis

Run Bandit (Python SAST):
```bash
bandit -r ros2_workspace/src/ -ll -f json -o security-report.json
```

**Critical findings** (must fix):
- SQL injection
- Command injection
- Hardcoded secrets
- Weak crypto

**High findings** (should fix):
- Insecure randomness
- Weak hashing
- Path traversal

### 2. Dependency Scanning

Run Trivy (container scanning):
```bash
docker run --rm -v $(pwd):/app aquasec/trivy fs /app --severity CRITICAL,HIGH
```

**Fix vulnerabilities**:
```bash
# Update dependencies
pip install --upgrade ultralytics torch opencv-python

# Rebuild containers
docker-compose build --no-cache
```

### 3. Container Hardening

**Dockerfile best practices**:
```dockerfile
# Use official images
FROM ros:humble

# Run as non-root
RUN useradd -m -s /bin/bash sentinel
USER sentinel

# Read-only root filesystem
RUN chmod -R 555 /opt/sentinel

# Drop capabilities
# (configured in docker-compose)
```

**docker-compose.yml**:
```yaml
services:
  sentinel_edge:
    cap_drop:
      - ALL
    cap_add:
      - NET_BIND_SERVICE
    read_only: true
    security_opt:
      - no-new-privileges:true
    tmpfs:
      - /tmp
```

---

## Security Checklist

### Pre-Deployment

- [ ] SROS2 keystore generated
- [ ] TLS certificates generated (valid for 1+ year)
- [ ] Docker secrets created (strong passwords)
- [ ] Firewall rules configured
- [ ] VPN tunnel tested (if using)
- [ ] Bandit scan passed (0 critical/high)
- [ ] Trivy scan passed (0 critical vulnerabilities)
- [ ] No secrets in Git history (`git secrets --scan-history`)

### Post-Deployment

- [ ] SROS2 verified (tcpdump shows encrypted traffic)
- [ ] TLS verified (openssl s_client test)
- [ ] Health endpoints responding (`/healthz`)
- [ ] Logs showing no authentication errors
- [ ] Grafana dashboard showing normal metrics
- [ ] Test alert successfully sent

### Ongoing Maintenance

- [ ] Rotate secrets every 90 days
- [ ] Renew TLS certificates before expiry
- [ ] Update dependencies monthly
- [ ] Review security logs weekly
- [ ] Run penetration test quarterly
- [ ] Audit user access quarterly

---

## Compliance

### OWASP Top 10 Coverage

| Risk | Mitigation |
|------|-----------|
| A01: Broken Access Control | ROS2 security policies |
| A02: Cryptographic Failures | TLS 1.3 + strong ciphers |
| A03: Injection | Input validation, parameterized queries |
| A04: Insecure Design | Threat modeling completed |
| A05: Security Misconfiguration | Hardened defaults, audit logging |
| A06: Vulnerable Components | Dependency scanning (Trivy) |
| A07: ID/Auth Failures | Mutual TLS, no default credentials |
| A08: Software/Data Integrity | Code signing, hash verification |
| A09: Logging Failures | Centralized logging (Loki) |
| A10: SSRF | Allowlist for external requests |

### ISO/IEC 27001

See `COMPLIANCE_ISO27001.md` for full checklist.

---

## Incident Response

### Security Event Detection

**Indicators of Compromise (IOCs)**:
- Unexpected authentication failures
- DDS traffic from unknown IPs
- Abnormal CPU/network usage
- Failed secret reads
- Certificate validation errors

**Automated alerting**:
```yaml
# Prometheus alerting rules
groups:
  - name: security
    rules:
      - alert: UnauthorizedAccess
        expr: rate(ros2_auth_failures[5m]) > 5
        for: 1m
        annotations:
          summary: "Multiple authentication failures detected"
```

### Incident Response Plan

1. **Detect**: Grafana alert fires
2. **Contain**: Revoke compromised certificates
3. **Investigate**: Review logs in Loki
4. **Remediate**: Patch vulnerability, rotate secrets
5. **Document**: Create incident report
6. **Learn**: Update runbook

---

## Contact

Security issues: security@sentinel.example.com
PGP Key: [Link to public key]

**DO NOT** disclose security vulnerabilities publicly.

---

**Document Version**: 1.0.0
**Next Review**: 2025-11-15
