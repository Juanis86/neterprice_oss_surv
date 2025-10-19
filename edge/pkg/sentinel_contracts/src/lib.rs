//! Sentinel Protobuf Contracts v1
//!
//! This crate provides Rust bindings for the Sentinel protocol buffer contracts.
//! All generated code is included from the contracts/gen/rust directory.

// Include generated protobuf code
pub mod frame_key;
pub mod detection;
pub mod track3d;
pub mod alert;
pub mod mapdelta;
pub mod command;
pub mod health;

// Re-export commonly used types
pub use frame_key::FrameKey;
pub use detection::Detection;
pub use track3d::Track3D;
pub use alert::Alert;
pub use mapdelta::MapDelta;
pub use command::Command;
pub use health::Health;
