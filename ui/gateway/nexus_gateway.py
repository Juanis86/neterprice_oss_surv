#!/usr/bin/env python3
"""
NEXUS Corp - Secure Gateway with JWT Authentication
Puente seguro entre Unity (WebSocket/HTTP) y NATS con autenticación JWT completa
"""

import asyncio
import json
import logging
import os
from typing import Set, Optional, Dict, Any
from aiohttp import web
import nats
from nats.aio.client import Client as NATS
import websockets
from websockets.server import serve

from auth import JWTAuth

logging.basicConfig(level=logging.INFO, format='%(asctime)s - %(name)s - %(levelname)s - %(message)s')
logger = logging.getLogger(__name__)

class NexusGateway:
    """
    NEXUS Corp Gateway with dual interface:
    - HTTP REST API (login, refresh, logout)
    - WebSocket (authenticated real-time NATS events)
    """

    def __init__(
        self,
        nats_url: str = "nats://localhost:4222",
        redis_url: str = "redis://localhost:6379",
        ws_port: int = 8765,
        http_port: int = 8766
    ):
        self.nats_url = nats_url
        self.redis_url = redis_url
        self.ws_port = ws_port
        self.http_port = http_port

        self.nats_client: Optional[NATS] = None
        self.ws_clients: Set[websockets.WebSocketServerProtocol] = set()
        self.auth: Optional[JWTAuth] = None
        self.http_app: Optional[web.Application] = None

    async def connect_nats(self):
        """Connect to NATS server"""
        try:
            self.nats_client = await nats.connect(self.nats_url)
            logger.info(f"✅ Connected to NATS: {self.nats_url}")

            await self.nats_client.subscribe("events.>", cb=self.on_nats_message)
            logger.info("✅ Subscribed to events.>")

        except Exception as e:
            logger.error(f"❌ Error connecting to NATS: {e}")
            raise

    async def on_nats_message(self, msg):
        """Handle incoming NATS messages and broadcast to authenticated WebSocket clients"""
        try:
            subject = msg.subject
            data = msg.data.decode()

            ws_msg = json.dumps({
                "subject": subject,
                "data": json.loads(data) if data else {}
            })

            if self.ws_clients:
                await asyncio.gather(
                    *[client.send(ws_msg) for client in self.ws_clients],
                    return_exceptions=True
                )
                logger.debug(f"📤 Broadcasted {subject} to {len(self.ws_clients)} clients")

        except Exception as e:
            logger.error(f"❌ Error handling NATS message: {e}")

    async def handle_websocket(self, websocket, path):
        """Handle authenticated WebSocket client connection"""
        client_id = f"{websocket.remote_address[0]}:{websocket.remote_address[1]}"

        authenticated_user = None

        try:
            first_message = await asyncio.wait_for(websocket.recv(), timeout=10.0)
            auth_data = json.loads(first_message)

            if auth_data.get("type") != "auth":
                await websocket.send(json.dumps({
                    "type": "error",
                    "message": "First message must be auth type with token"
                }))
                await websocket.close(1008, "Authentication required")
                return

            token = auth_data.get("token")
            if not token:
                await websocket.send(json.dumps({
                    "type": "error",
                    "message": "Missing token in auth message"
                }))
                await websocket.close(1008, "Token required")
                return

            payload = self.auth.verify_access_token(token)
            if not payload:
                await websocket.send(json.dumps({
                    "type": "error",
                    "message": "Invalid or expired token"
                }))
                await websocket.close(1008, "Invalid token")
                return

            authenticated_user = payload["sub"]
            logger.info(f"✅ WebSocket client authenticated: {client_id} (user: {authenticated_user})")

            self.ws_clients.add(websocket)

            await websocket.send(json.dumps({
                "type": "auth_success",
                "message": f"Authenticated as {authenticated_user}",
                "username": authenticated_user,
                "role": payload.get("role", "unknown")
            }))

            async for message in websocket:
                try:
                    data = json.loads(message)

                    if data.get("type") == "ping":
                        await websocket.send(json.dumps({"type": "pong"}))

                    elif data.get("type") == "subscribe":
                        subject = data.get("subject", "events.>")
                        logger.info(f"📥 {authenticated_user} subscribed to {subject}")

                except json.JSONDecodeError:
                    logger.warning(f"⚠️  Invalid JSON from {client_id}: {message}")

        except asyncio.TimeoutError:
            logger.warning(f"⚠️  Authentication timeout for {client_id}")
            await websocket.close(1008, "Authentication timeout")
        except websockets.exceptions.ConnectionClosed:
            logger.info(f"🔌 Client disconnected: {client_id}")
        except Exception as e:
            logger.error(f"❌ Error handling WebSocket {client_id}: {e}")
        finally:
            if websocket in self.ws_clients:
                self.ws_clients.remove(websocket)

    async def http_login(self, request: web.Request) -> web.Response:
        """HTTP POST /auth/login - Authenticate user"""
        try:
            data = await request.json()
            username = data.get("username")
            password = data.get("password")

            if not username or not password:
                return web.json_response(
                    {"error": "Missing username or password"},
                    status=400
                )

            result = await self.auth.login(username, password)

            if not result:
                return web.json_response(
                    {"error": "Invalid credentials"},
                    status=401
                )

            logger.info(f"✅ HTTP login successful: {username}")
            return web.json_response(result, status=200)

        except Exception as e:
            logger.error(f"❌ Login error: {e}")
            return web.json_response(
                {"error": "Internal server error"},
                status=500
            )

    async def http_refresh(self, request: web.Request) -> web.Response:
        """HTTP POST /auth/refresh - Refresh access token"""
        try:
            data = await request.json()
            refresh_token = data.get("refresh_token")

            if not refresh_token:
                return web.json_response(
                    {"error": "Missing refresh_token"},
                    status=400
                )

            result = await self.auth.refresh(refresh_token)

            if not result:
                return web.json_response(
                    {"error": "Invalid or expired refresh token"},
                    status=401
                )

            logger.info("✅ HTTP token refreshed")
            return web.json_response(result, status=200)

        except Exception as e:
            logger.error(f"❌ Refresh error: {e}")
            return web.json_response(
                {"error": "Internal server error"},
                status=500
            )

    async def http_logout(self, request: web.Request) -> web.Response:
        """HTTP POST /auth/logout - Revoke refresh token"""
        try:
            data = await request.json()
            refresh_token = data.get("refresh_token")

            if not refresh_token:
                return web.json_response(
                    {"error": "Missing refresh_token"},
                    status=400
                )

            await self.auth.logout(refresh_token)

            logger.info("✅ HTTP logout successful")
            return web.json_response(
                {"message": "Logged out successfully"},
                status=200
            )

        except Exception as e:
            logger.error(f"❌ Logout error: {e}")
            return web.json_response(
                {"error": "Internal server error"},
                status=500
            )

    async def http_health(self, request: web.Request) -> web.Response:
        """HTTP GET /health - Health check"""
        health_status = {
            "status": "healthy",
            "nats_connected": self.nats_client is not None and self.nats_client.is_connected,
            "redis_connected": self.auth.redis_client is not None,
            "ws_clients": len(self.ws_clients),
            "service": "NEXUS Gateway",
            "version": "1.0.0"
        }
        return web.json_response(health_status, status=200)

    async def start_http_server(self):
        """Start HTTP REST API server"""
        self.http_app = web.Application()

        self.http_app.router.add_post("/auth/login", self.http_login)
        self.http_app.router.add_post("/auth/refresh", self.http_refresh)
        self.http_app.router.add_post("/auth/logout", self.http_logout)
        self.http_app.router.add_get("/health", self.http_health)

        runner = web.AppRunner(self.http_app)
        await runner.setup()

        site = web.TCPSite(runner, "0.0.0.0", self.http_port)
        await site.start()

        logger.info(f"✅ HTTP API listening on http://0.0.0.0:{self.http_port}")
        logger.info("   Endpoints: POST /auth/login, POST /auth/refresh, POST /auth/logout, GET /health")

    async def start(self):
        """Start the complete NEXUS Gateway (HTTP + WebSocket + NATS)"""
        logger.info("🚀 Starting NEXUS Corp Gateway...")

        self.auth = JWTAuth(redis_url=self.redis_url)
        await self.auth.connect_redis()

        await self.connect_nats()

        await self.start_http_server()

        async with serve(self.handle_websocket, "0.0.0.0", self.ws_port):
            logger.info(f"✅ WebSocket server listening on ws://0.0.0.0:{self.ws_port}")
            logger.info("   Unity can connect with JWT authentication!")
            logger.info("\n🔷 NEXUS Gateway ready for secure connections")

            await asyncio.Future()

async def main():
    """Main entry point"""
    nats_url = os.getenv("NATS_URL", "nats://localhost:4222")
    redis_url = os.getenv("REDIS_URL", "redis://localhost:6379")
    ws_port = int(os.getenv("WS_PORT", "8765"))
    http_port = int(os.getenv("HTTP_PORT", "8766"))

    gateway = NexusGateway(
        nats_url=nats_url,
        redis_url=redis_url,
        ws_port=ws_port,
        http_port=http_port
    )

    try:
        await gateway.start()
    except KeyboardInterrupt:
        logger.info("\n👋 Shutting down NEXUS Gateway...")
    except Exception as e:
        logger.error(f"❌ Fatal error: {e}")
        raise

if __name__ == "__main__":
    asyncio.run(main())
