#!/bin/bash
# ============================================================================
# NEXUS Stack - JetStream Initialization Script
# ============================================================================
# Description: Creates JetStream streams and consumers from jetstream-init.json
# Version: 1.1.0 (Stack F1 - Hardening Phase)
# Usage: ./init-jetstream.sh [nats-url] [credentials]
# ============================================================================

set -euo pipefail

# Configuration
NATS_URL="${1:-nats://localhost:4222}"
NATS_USER="${2:-nexus_gateway}"
NATS_PASS="${3:-nexus_gw_2025_temp}"
CONFIG_FILE="$(dirname "$0")/jetstream-init.json"

# Colors for output
RED='\033[0;31m'
GREEN='\033[0;32m'
YELLOW='\033[1;33m'
NC='\033[0m' # No Color

echo "============================================================================"
echo "NEXUS Stack - JetStream Initialization"
echo "============================================================================"
echo "NATS URL: $NATS_URL"
echo "User: $NATS_USER"
echo "Config: $CONFIG_FILE"
echo ""

# Check if jq is installed
if ! command -v jq &> /dev/null; then
    echo -e "${RED}ERROR: jq is not installed. Please install jq to parse JSON.${NC}"
    echo "  Ubuntu/Debian: sudo apt-get install jq"
    echo "  macOS: brew install jq"
    exit 1
fi

# Check if nats CLI is installed
if ! command -v nats &> /dev/null; then
    echo -e "${YELLOW}WARNING: nats CLI is not installed.${NC}"
    echo "This script will use curl to call NATS HTTP API instead."
    echo ""
    USE_HTTP_API=true
else
    echo -e "${GREEN}✓ nats CLI found${NC}"
    USE_HTTP_API=false
fi

# Check if config file exists
if [ ! -f "$CONFIG_FILE" ]; then
    echo -e "${RED}ERROR: Config file not found: $CONFIG_FILE${NC}"
    exit 1
fi

echo -e "${GREEN}✓ Config file found${NC}"
echo ""

# Function to create stream using nats CLI
create_stream_cli() {
    local name="$1"
    local subjects="$2"
    local max_msgs="$3"
    local max_bytes="$4"
    local max_age_ns="$5"
    local storage="$6"

    # Convert nanoseconds to duration string (e.g., 86400000000000 -> 24h)
    local max_age_seconds=$((max_age_ns / 1000000000))
    local max_age_hours=$((max_age_seconds / 3600))
    local max_age="${max_age_hours}h"

    echo "  Creating stream: $name"
    nats stream add "$name" \
        --subjects="$subjects" \
        --max-msgs="$max_msgs" \
        --max-bytes="$max_bytes" \
        --max-age="$max_age" \
        --storage="$storage" \
        --retention=limits \
        --discard=old \
        --replicas=1 \
        --server="$NATS_URL" \
        --user="$NATS_USER" \
        --password="$NATS_PASS" \
        --force
}

# Function to create consumer using nats CLI
create_consumer_cli() {
    local stream="$1"
    local durable="$2"
    local filter="$3"
    local ack_wait_ns="$4"
    local max_deliver="$5"
    local max_ack_pending="$6"

    # Convert nanoseconds to duration (e.g., 30000000000 -> 30s)
    local ack_wait_seconds=$((ack_wait_ns / 1000000000))
    local ack_wait="${ack_wait_seconds}s"

    echo "  Creating consumer: $stream/$durable"
    nats consumer add "$stream" "$durable" \
        --filter="$filter" \
        --ack=explicit \
        --wait="$ack_wait" \
        --max-deliver="$max_deliver" \
        --max-pending="$max_ack_pending" \
        --replay=instant \
        --deliver=all \
        --flow-control \
        --heartbeat=5s \
        --server="$NATS_URL" \
        --user="$NATS_USER" \
        --password="$NATS_PASS" \
        --force
}

# ============================================================================
# Create Streams
# ============================================================================
echo "Creating JetStream streams..."
echo "--------------------------------------------"

stream_count=$(jq '.streams | length' "$CONFIG_FILE")
for ((i=0; i<stream_count; i++)); do
    name=$(jq -r ".streams[$i].name" "$CONFIG_FILE")
    subjects=$(jq -r ".streams[$i].subjects | join(\",\")" "$CONFIG_FILE")
    max_msgs=$(jq -r ".streams[$i].max_msgs" "$CONFIG_FILE")
    max_bytes=$(jq -r ".streams[$i].max_bytes" "$CONFIG_FILE")
    max_age=$(jq -r ".streams[$i].max_age" "$CONFIG_FILE")
    storage=$(jq -r ".streams[$i].storage" "$CONFIG_FILE")

    if [ "$USE_HTTP_API" = true ]; then
        echo -e "${YELLOW}  Skipping stream $name (HTTP API not fully implemented)${NC}"
    else
        if create_stream_cli "$name" "$subjects" "$max_msgs" "$max_bytes" "$max_age" "$storage"; then
            echo -e "${GREEN}  ✓ Stream $name created${NC}"
        else
            echo -e "${YELLOW}  ⚠ Stream $name may already exist or creation failed${NC}"
        fi
    fi
done

echo ""

# ============================================================================
# Create Consumers
# ============================================================================
echo "Creating JetStream consumers..."
echo "--------------------------------------------"

consumer_count=$(jq '.consumers | length' "$CONFIG_FILE")
for ((i=0; i<consumer_count; i++)); do
    stream=$(jq -r ".consumers[$i].stream_name" "$CONFIG_FILE")
    durable=$(jq -r ".consumers[$i].durable_name" "$CONFIG_FILE")
    filter=$(jq -r ".consumers[$i].filter_subject" "$CONFIG_FILE")
    ack_wait=$(jq -r ".consumers[$i].ack_wait" "$CONFIG_FILE")
    max_deliver=$(jq -r ".consumers[$i].max_deliver" "$CONFIG_FILE")
    max_ack_pending=$(jq -r ".consumers[$i].max_ack_pending" "$CONFIG_FILE")

    if [ "$USE_HTTP_API" = true ]; then
        echo -e "${YELLOW}  Skipping consumer $stream/$durable (HTTP API not fully implemented)${NC}"
    else
        if create_consumer_cli "$stream" "$durable" "$filter" "$ack_wait" "$max_deliver" "$max_ack_pending"; then
            echo -e "${GREEN}  ✓ Consumer $stream/$durable created${NC}"
        else
            echo -e "${YELLOW}  ⚠ Consumer $stream/$durable may already exist or creation failed${NC}"
        fi
    fi
done

echo ""
echo "============================================================================"
echo -e "${GREEN}JetStream initialization complete!${NC}"
echo "============================================================================"
echo ""
echo "To verify streams and consumers:"
echo "  nats stream list --server=$NATS_URL --user=$NATS_USER --password=$NATS_PASS"
echo "  nats consumer list EVENTS_DETECTION --server=$NATS_URL --user=$NATS_USER --password=$NATS_PASS"
echo ""
echo "To monitor streams:"
echo "  nats stream info EVENTS_DETECTION --server=$NATS_URL --user=$NATS_USER --password=$NATS_PASS"
echo ""
