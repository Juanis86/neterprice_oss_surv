//! NEXUS Gateway - HTTP REST API with JWT Authentication
//! Entry point for the gateway service

use axum::{
    extract::{Json, State},
    http::StatusCode,
    response::{IntoResponse, Response},
    routing::{get, post},
    Router,
};
use clap::Parser;
use nexus_gateway::{JwtAuth, LoginResponse};
use serde::{Deserialize, Serialize};
use std::sync::Arc;
use tracing::{error, info};
use tracing_subscriber::{layer::SubscriberExt, util::SubscriberInitExt};

/// Gateway configuration
#[derive(Parser, Debug)]
#[command(name = "nexus-gateway")]
#[command(version = "1.0.0")]
struct Args {
    /// HTTP port
    #[arg(short = 'p', long, env = "HTTP_PORT", default_value = "8766")]
    http_port: u16,

    /// JWT secret
    #[arg(long, env = "JWT_SECRET", default_value = "nexus_secret_change_in_production")]
    jwt_secret: String,

    /// Access token expiry (seconds)
    #[arg(long, default_value = "3600")]
    token_expiry: i64,
}

/// Application state
#[derive(Clone)]
struct AppState {
    jwt_auth: Arc<JwtAuth>,
}

/// Login request
#[derive(Debug, Deserialize)]
struct LoginRequest {
    username: String,
    password: String,
}

/// Health check response
#[derive(Debug, Serialize)]
struct HealthResponse {
    status: String,
    service: String,
    version: String,
}

#[tokio::main]
async fn main() -> anyhow::Result<()> {
    let _ = dotenvy::dotenv();

    tracing_subscriber::registry()
        .with(
            tracing_subscriber::EnvFilter::try_from_default_env()
                .unwrap_or_else(|_| "info,nexus_gateway=debug".into()),
        )
        .with(tracing_subscriber::fmt::layer())
        .init();

    let args = Args::parse();

    info!("🔷 NEXUS Gateway v1.0.0");
    info!("   HTTP API + JWT Authentication");
    info!("");

    let jwt_auth = Arc::new(JwtAuth::new(args.jwt_secret, args.token_expiry));

    let state = AppState { jwt_auth };

    let app = Router::new()
        .route("/health", get(health_handler))
        .route("/auth/login", post(login_handler))
        .with_state(state);

    let addr = format!("0.0.0.0:{}", args.http_port);
    info!("✅ HTTP API listening on http://{}", addr);
    info!("   Endpoints:");
    info!("   - GET  /health");
    info!("   - POST /auth/login");
    info!("");
    info!("🔒 Default credentials:");
    info!("   - admin / nexus2025 (role: admin)");
    info!("   - operator / operator123 (role: operator)");
    info!("   - viewer / viewer123 (role: viewer)");
    info!("");
    info!("Press Ctrl+C to shutdown");

    let listener = tokio::net::TcpListener::bind(&addr).await?;
    axum::serve(listener, app).await?;

    Ok(())
}

/// Health check endpoint
async fn health_handler() -> Json<HealthResponse> {
    Json(HealthResponse {
        status: "healthy".to_string(),
        service: "NEXUS Gateway".to_string(),
        version: "1.0.0".to_string(),
    })
}

/// Login endpoint
async fn login_handler(
    State(state): State<AppState>,
    Json(payload): Json<LoginRequest>,
) -> Response {
    if !state.jwt_auth.authenticate(&payload.username, &payload.password) {
        return (
            StatusCode::UNAUTHORIZED,
            Json(serde_json::json!({
                "error": "Invalid credentials"
            })),
        )
            .into_response();
    }

    let role = state
        .jwt_auth
        .get_user_role(&payload.username)
        .unwrap_or_else(|| "viewer".to_string());

    match state.jwt_auth.generate_access_token(&payload.username, &role) {
        Ok(token) => {
            let response = LoginResponse {
                access_token: token,
                token_type: "Bearer".to_string(),
                expires_in: 3600,
                role: role.clone(),
                username: payload.username.clone(),
            };

            info!("✅ Login successful: {} (role: {})", payload.username, role);

            Json(response).into_response()
        }
        Err(e) => {
            error!("❌ Token generation failed: {}", e);
            (
                StatusCode::INTERNAL_SERVER_ERROR,
                Json(serde_json::json!({
                    "error": "Internal server error"
                })),
            )
                .into_response()
        }
    }
}
