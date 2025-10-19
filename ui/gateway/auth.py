#!/usr/bin/env python3
"""
JWT Authentication Module for NEXUS Corp Gateway
Handles JWT token generation, validation, and refresh tokens with Redis
"""

import os
import jwt
import redis.asyncio as redis
from datetime import datetime, timedelta
from typing import Optional, Dict, Any
import secrets
import hashlib
import logging

logger = logging.getLogger(__name__)

class JWTAuth:
    """JWT Authentication manager with Redis-backed refresh tokens"""

    def __init__(
        self,
        secret_key: Optional[str] = None,
        redis_url: str = "redis://localhost:6379",
        access_token_expiry: int = 3600,  # 1 hour
        refresh_token_expiry: int = 604800,  # 7 days
    ):
        """
        Initialize JWT authentication

        Args:
            secret_key: JWT secret key (generated if not provided)
            redis_url: Redis connection URL
            access_token_expiry: Access token TTL in seconds
            refresh_token_expiry: Refresh token TTL in seconds
        """
        self.secret_key = secret_key or os.getenv("JWT_SECRET") or self._generate_secret()
        self.redis_url = redis_url
        self.access_token_expiry = access_token_expiry
        self.refresh_token_expiry = refresh_token_expiry
        self.redis_client: Optional[redis.Redis] = None

        # Default users (should be moved to database in production)
        self.users = {
            "admin": self._hash_password("nexus2025"),
            "operator": self._hash_password("operator123"),
            "viewer": self._hash_password("viewer123"),
        }

        logger.info("🔐 JWT Authentication initialized")

    def _generate_secret(self) -> str:
        """Generate a secure random secret key"""
        return secrets.token_urlsafe(32)

    def _hash_password(self, password: str) -> str:
        """Hash password using SHA-256"""
        return hashlib.sha256(password.encode()).hexdigest()

    async def connect_redis(self):
        """Connect to Redis for refresh token storage"""
        try:
            self.redis_client = await redis.from_url(
                self.redis_url,
                encoding="utf-8",
                decode_responses=True
            )
            await self.redis_client.ping()
            logger.info(f"✅ Connected to Redis: {self.redis_url}")
        except Exception as e:
            logger.error(f"❌ Error connecting to Redis: {e}")
            raise

    async def close(self):
        """Close Redis connection"""
        if self.redis_client:
            await self.redis_client.close()

    def authenticate(self, username: str, password: str) -> bool:
        """
        Authenticate user credentials

        Args:
            username: Username
            password: Plain text password

        Returns:
            True if credentials are valid
        """
        hashed_password = self._hash_password(password)
        return self.users.get(username) == hashed_password

    def generate_access_token(self, username: str, role: str = "operator") -> str:
        """
        Generate JWT access token

        Args:
            username: Username
            role: User role (admin/operator/viewer)

        Returns:
            JWT access token
        """
        now = datetime.utcnow()
        payload = {
            "sub": username,
            "role": role,
            "iat": now,
            "exp": now + timedelta(seconds=self.access_token_expiry),
            "type": "access"
        }

        token = jwt.encode(payload, self.secret_key, algorithm="HS256")
        logger.debug(f"✅ Generated access token for {username}")
        return token

    async def generate_refresh_token(self, username: str) -> str:
        """
        Generate and store refresh token in Redis

        Args:
            username: Username

        Returns:
            Refresh token
        """
        if not self.redis_client:
            raise RuntimeError("Redis not connected")

        token = secrets.token_urlsafe(32)
        redis_key = f"nexus:refresh:{token}"

        await self.redis_client.setex(
            redis_key,
            self.refresh_token_expiry,
            username
        )

        logger.debug(f"✅ Generated refresh token for {username}")
        return token

    def verify_access_token(self, token: str) -> Optional[Dict[str, Any]]:
        """
        Verify and decode JWT access token

        Args:
            token: JWT access token

        Returns:
            Decoded payload or None if invalid
        """
        try:
            payload = jwt.decode(
                token,
                self.secret_key,
                algorithms=["HS256"]
            )

            if payload.get("type") != "access":
                logger.warning("⚠️  Invalid token type")
                return None

            return payload

        except jwt.ExpiredSignatureError:
            logger.warning("⚠️  Token expired")
            return None
        except jwt.InvalidTokenError as e:
            logger.warning(f"⚠️  Invalid token: {e}")
            return None

    async def verify_refresh_token(self, token: str) -> Optional[str]:
        """
        Verify refresh token and return username

        Args:
            token: Refresh token

        Returns:
            Username or None if invalid
        """
        if not self.redis_client:
            raise RuntimeError("Redis not connected")

        redis_key = f"nexus:refresh:{token}"
        username = await self.redis_client.get(redis_key)

        if not username:
            logger.warning("⚠️  Invalid or expired refresh token")
            return None

        return username

    async def revoke_refresh_token(self, token: str):
        """
        Revoke a refresh token

        Args:
            token: Refresh token to revoke
        """
        if not self.redis_client:
            raise RuntimeError("Redis not connected")

        redis_key = f"nexus:refresh:{token}"
        await self.redis_client.delete(redis_key)
        logger.debug("✅ Revoked refresh token")

    async def login(self, username: str, password: str) -> Optional[Dict[str, str]]:
        """
        Perform login and generate tokens

        Args:
            username: Username
            password: Password

        Returns:
            Dict with access_token and refresh_token or None
        """
        if not self.authenticate(username, password):
            logger.warning(f"⚠️  Failed login attempt for {username}")
            return None

        # Determine role based on username
        role = "admin" if username == "admin" else "operator" if username == "operator" else "viewer"

        access_token = self.generate_access_token(username, role)
        refresh_token = await self.generate_refresh_token(username)

        logger.info(f"✅ Successful login for {username} (role: {role})")

        return {
            "access_token": access_token,
            "refresh_token": refresh_token,
            "token_type": "Bearer",
            "expires_in": self.access_token_expiry,
            "role": role,
            "username": username
        }

    async def refresh(self, refresh_token: str) -> Optional[Dict[str, str]]:
        """
        Refresh access token using refresh token

        Args:
            refresh_token: Valid refresh token

        Returns:
            Dict with new access_token or None
        """
        username = await self.verify_refresh_token(refresh_token)

        if not username:
            return None

        role = "admin" if username == "admin" else "operator" if username == "operator" else "viewer"
        access_token = self.generate_access_token(username, role)

        logger.info(f"✅ Refreshed access token for {username}")

        return {
            "access_token": access_token,
            "token_type": "Bearer",
            "expires_in": self.access_token_expiry
        }

    async def logout(self, refresh_token: str):
        """
        Logout by revoking refresh token

        Args:
            refresh_token: Refresh token to revoke
        """
        await self.revoke_refresh_token(refresh_token)
        logger.info("✅ User logged out")

    def extract_token_from_header(self, auth_header: str) -> Optional[str]:
        """
        Extract JWT token from Authorization header

        Args:
            auth_header: Authorization header value

        Returns:
            Token or None
        """
        if not auth_header:
            return None

        parts = auth_header.split()
        if len(parts) != 2 or parts[0].lower() != "bearer":
            return None

        return parts[1]
