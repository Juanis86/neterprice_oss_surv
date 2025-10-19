//! NEXUS Gateway Library
//! HTTP REST API + WebSocket + JWT Authentication + NATS Integration

pub mod jwt;

pub use jwt::{Claims, JwtAuth, LoginResponse};
