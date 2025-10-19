#!/usr/bin/env python3
"""
NATS WebSocket Gateway - Puente entre Unity (WebSocket) y NATS
Permite que Unity reciba eventos en tiempo real del backend
"""

import asyncio
import json
import logging
from typing import Set
import nats
from nats.aio.client import Client as NATS
import websockets
from websockets.server import serve

logging.basicConfig(level=logging.INFO)
logger = logging.getLogger(__name__)

class NatsWsGateway:
    def __init__(self, nats_url: str = "nats://localhost:4222", ws_port: int = 8765):
        self.nats_url = nats_url
        self.ws_port = ws_port
        self.nats_client: NATS = None
        self.ws_clients: Set[websockets.WebSocketServerProtocol] = set()

    async def connect_nats(self):
        """Connect to NATS server"""
        try:
            self.nats_client = await nats.connect(self.nats_url)
            logger.info(f"✅ Connected to NATS: {self.nats_url}")

            # Subscribe to all Sentinel events
            await self.nats_client.subscribe("events.>", cb=self.on_nats_message)
            logger.info("✅ Subscribed to events.>")

        except Exception as e:
            logger.error(f"❌ Error connecting to NATS: {e}")
            raise

    async def on_nats_message(self, msg):
        """Handle incoming NATS messages and broadcast to WebSocket clients"""
        try:
            subject = msg.subject
            data = msg.data.decode()

            # Create WebSocket message
            ws_msg = json.dumps({
                "subject": subject,
                "data": json.loads(data) if data else {}
            })

            # Broadcast to all connected WebSocket clients
            if self.ws_clients:
                await asyncio.gather(
                    *[client.send(ws_msg) for client in self.ws_clients],
                    return_exceptions=True
                )
                logger.debug(f"📤 Broadcasted {subject} to {len(self.ws_clients)} clients")

        except Exception as e:
            logger.error(f"❌ Error handling NATS message: {e}")

    async def handle_websocket(self, websocket, path):
        """Handle WebSocket client connection"""
        client_id = f"{websocket.remote_address[0]}:{websocket.remote_address[1]}"
        logger.info(f"🔌 WebSocket client connected: {client_id}")

        self.ws_clients.add(websocket)

        try:
            # Send welcome message
            await websocket.send(json.dumps({
                "type": "connection",
                "status": "connected",
                "message": "Connected to Sentinel NATS Gateway"
            }))

            # Keep connection alive and handle incoming messages
            async for message in websocket:
                try:
                    data = json.loads(message)

                    # Handle subscription requests from Unity
                    if data.get("type") == "subscribe":
                        subject = data.get("subject", "events.>")
                        logger.info(f"📥 Client {client_id} subscribed to {subject}")
                        # Unity is already receiving all events via broadcast

                    # Handle ping/pong
                    elif data.get("type") == "ping":
                        await websocket.send(json.dumps({"type": "pong"}))

                except json.JSONDecodeError:
                    logger.warning(f"⚠️  Invalid JSON from {client_id}: {message}")

        except websockets.exceptions.ConnectionClosed:
            logger.info(f"🔌 Client disconnected: {client_id}")
        except Exception as e:
            logger.error(f"❌ Error handling WebSocket client {client_id}: {e}")
        finally:
            self.ws_clients.remove(websocket)

    async def start(self):
        """Start the gateway"""
        logger.info("🚀 Starting NATS WebSocket Gateway...")

        # Connect to NATS
        await self.connect_nats()

        # Start WebSocket server
        async with serve(self.handle_websocket, "0.0.0.0", self.ws_port):
            logger.info(f"✅ WebSocket server listening on ws://0.0.0.0:{self.ws_port}")
            logger.info("   Unity can now connect and receive real-time events!")

            # Keep running
            await asyncio.Future()  # run forever

async def main():
    gateway = NatsWsGateway(
        nats_url="nats://localhost:4222",
        ws_port=8765
    )

    try:
        await gateway.start()
    except KeyboardInterrupt:
        logger.info("\n👋 Shutting down gateway...")
    except Exception as e:
        logger.error(f"❌ Fatal error: {e}")
        raise

if __name__ == "__main__":
    asyncio.run(main())
