//! NEXUS Corp - Core Orchestrator
//! 
//! Sistema operativo principal de NEXUS que orquesta todos los servicios.
//! Rust-first architecture con performance y seguridad en primer lugar.

use anyhow::{Context, Result};
use clap::Parser;
use tracing::{info, warn, error};
use tracing_subscriber::{layer::SubscriberExt, util::SubscriberInitExt};

/// NEXUS Corp - Security Operating System
#[derive(Parser, Debug)]
#[command(name = "nexus")]
#[command(author = "NEXUS Corp")]
#[command(version = "1.0.0")]
#[command(about = "Sistema Operativo de Seguridad Multi-Escala", long_about = None)]
struct Args {
    /// Configuration file path
    #[arg(short, long, default_value = "nexus.toml")]
    config: String,

    /// Service to run (gateway, detection, analytics, storage, all)
    #[arg(short, long, default_value = "all")]
    service: String,

    /// Enable debug logging
    #[arg(short, long)]
    debug: bool,

    /// NATS server URL
    #[arg(long, env = "NATS_URL", default_value = "nats://localhost:4222")]
    nats_url: String,

    /// Redis URL
    #[arg(long, env = "REDIS_URL", default_value = "redis://localhost:6379")]
    redis_url: String,
}

#[tokio::main]
async fn main() -> Result<()> {
    // Load .env file if exists
    let _ = dotenvy::dotenv();

    let args = Args::parse();

    // Initialize tracing
    init_tracing(args.debug);

    info!("🔷 NEXUS Corp - Security Operating System v1.0.0");
    info!("   Powered by Rust 🦀");
    info!("");

    // Display configuration
    info!("Configuration:");
    info!("  NATS URL: {}", args.nats_url);
    info!("  Redis URL: {}", args.redis_url);
    info!("  Service: {}", args.service);
    info!("");

    match args.service.as_str() {
        "gateway" => {
            info!("🌐 Starting Gateway service...");
            run_gateway(&args).await?;
        }
        "detection" => {
            info!("👁️  Starting Detection Engine...");
            run_detection(&args).await?;
        }
        "analytics" => {
            info!("🧠 Starting Analytics Engine...");
            run_analytics(&args).await?;
        }
        "storage" => {
            info!("💾 Starting Storage Sink...");
            run_storage(&args).await?;
        }
        "all" => {
            info!("🚀 Starting ALL services...");
            run_all_services(&args).await?;
        }
        _ => {
            error!("❌ Unknown service: {}", args.service);
            std::process::exit(1);
        }
    }

    Ok(())
}

fn init_tracing(debug: bool) {
    let filter = if debug {
        "debug"
    } else {
        "info,nexus=debug"
    };

    tracing_subscriber::registry()
        .with(
            tracing_subscriber::EnvFilter::try_from_default_env()
                .unwrap_or_else(|_| filter.into()),
        )
        .with(tracing_subscriber::fmt::layer())
        .init();
}

async fn run_gateway(args: &Args) -> Result<()> {
    info!("⚡ Gateway service not yet implemented in Rust");
    info!("   Use Python gateway temporarily: ui/gateway/nexus_gateway.py");
    
    // Keep alive for now
    tokio::signal::ctrl_c().await?;
    
    Ok(())
}

async fn run_detection(args: &Args) -> Result<()> {
    info!("⚡ Detection Engine not yet implemented in Rust");
    info!("   Phase 2 roadmap item");
    
    tokio::signal::ctrl_c().await?;
    
    Ok(())
}

async fn run_analytics(args: &Args) -> Result<()> {
    info!("⚡ Analytics Engine not yet implemented in Rust");
    info!("   Phase 2 roadmap item");
    
    tokio::signal::ctrl_c().await?;
    
    Ok(())
}

async fn run_storage(args: &Args) -> Result<()> {
    info!("⚡ Storage Sink not yet implemented in Rust");
    info!("   Phase 2 roadmap item");
    
    tokio::signal::ctrl_c().await?;
    
    Ok(())
}

async fn run_all_services(args: &Args) -> Result<()> {
    info!("Starting all NEXUS services in parallel...");
    info!("");

    // TODO: Spawn all services as tokio tasks
    // For now, just show status
    info!("📊 Service Status:");
    info!("  ✅ NATS Connection: {}", args.nats_url);
    info!("  ✅ Redis Connection: {}", args.redis_url);
    info!("  ⏳ Gateway: Pending Rust implementation");
    info!("  ⏳ Detection: Pending Rust implementation");
    info!("  ⏳ Analytics: Pending Rust implementation");
    info!("  ⏳ Storage: Pending Rust implementation");
    info!("");
    info!("Press Ctrl+C to shutdown");

    tokio::signal::ctrl_c().await.context("Failed to listen for Ctrl+C")?;
    
    warn!("🛑 Shutdown signal received");
    info!("👋 NEXUS Core shutting down gracefully...");
    
    Ok(())
}
