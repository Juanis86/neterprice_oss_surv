//! JWT Authentication Module for NEXUS Gateway
//! Handles token generation, validation, and user management

use anyhow::{Context, Result};
use chrono::{Duration, Utc};
use jsonwebtoken::{decode, encode, Algorithm, DecodingKey, EncodingKey, Header, Validation};
use serde::{Deserialize, Serialize};
use sha2::{Digest, Sha256};
use std::collections::HashMap;

/// JWT Claims
#[derive(Debug, Serialize, Deserialize, Clone)]
pub struct Claims {
    pub sub: String,           // Username
    pub role: String,          // User role (admin/operator/viewer)
    pub exp: i64,              // Expiration time
    pub iat: i64,              // Issued at
    #[serde(rename = "type")]
    pub token_type: String,    // "access" or "refresh"
}

/// User credentials
#[derive(Debug, Clone)]
pub struct User {
    pub username: String,
    pub password_hash: String,
    pub role: String,
}

/// JWT Authentication Manager
pub struct JwtAuth {
    secret: Vec<u8>,
    access_token_expiry: i64,  // seconds
    users: HashMap<String, User>,
}

impl JwtAuth {
    /// Create new JWT auth manager
    pub fn new(secret: String, access_token_expiry: i64) -> Self {
        let mut users = HashMap::new();
        
        // Default users (should be loaded from database in production)
        users.insert(
            "admin".to_string(),
            User {
                username: "admin".to_string(),
                password_hash: Self::hash_password("nexus2025"),
                role: "admin".to_string(),
            },
        );
        
        users.insert(
            "operator".to_string(),
            User {
                username: "operator".to_string(),
                password_hash: Self::hash_password("operator123"),
                role: "operator".to_string(),
            },
        );
        
        users.insert(
            "viewer".to_string(),
            User {
                username: "viewer".to_string(),
                password_hash: Self::hash_password("viewer123"),
                role: "viewer".to_string(),
            },
        );

        Self {
            secret: secret.into_bytes(),
            access_token_expiry,
            users,
        }
    }

    /// Hash password using SHA-256
    fn hash_password(password: &str) -> String {
        let mut hasher = Sha256::new();
        hasher.update(password.as_bytes());
        format!("{:x}", hasher.finalize())
    }

    /// Authenticate user credentials
    pub fn authenticate(&self, username: &str, password: &str) -> bool {
        if let Some(user) = self.users.get(username) {
            let hashed = Self::hash_password(password);
            user.password_hash == hashed
        } else {
            false
        }
    }

    /// Generate access token
    pub fn generate_access_token(&self, username: &str, role: &str) -> Result<String> {
        let now = Utc::now();
        let exp = now + Duration::seconds(self.access_token_expiry);

        let claims = Claims {
            sub: username.to_string(),
            role: role.to_string(),
            exp: exp.timestamp(),
            iat: now.timestamp(),
            token_type: "access".to_string(),
        };

        encode(
            &Header::default(),
            &claims,
            &EncodingKey::from_secret(&self.secret),
        )
        .context("Failed to encode JWT")
    }

    /// Verify and decode access token
    pub fn verify_access_token(&self, token: &str) -> Result<Claims> {
        let validation = Validation::new(Algorithm::HS256);
        
        let token_data = decode::<Claims>(
            token,
            &DecodingKey::from_secret(&self.secret),
            &validation,
        )
        .context("Invalid or expired token")?;

        if token_data.claims.token_type != "access" {
            anyhow::bail!("Invalid token type");
        }

        Ok(token_data.claims)
    }

    /// Get user role
    pub fn get_user_role(&self, username: &str) -> Option<String> {
        self.users.get(username).map(|u| u.role.clone())
    }
}

/// Login response
#[derive(Debug, Serialize, Deserialize)]
pub struct LoginResponse {
    pub access_token: String,
    pub token_type: String,
    pub expires_in: i64,
    pub role: String,
    pub username: String,
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn test_password_hashing() {
        let hash1 = JwtAuth::hash_password("test123");
        let hash2 = JwtAuth::hash_password("test123");
        assert_eq!(hash1, hash2);
    }

    #[test]
    fn test_authentication() {
        let auth = JwtAuth::new("test_secret".to_string(), 3600);
        assert!(auth.authenticate("admin", "nexus2025"));
        assert!(!auth.authenticate("admin", "wrong_password"));
        assert!(!auth.authenticate("nonexistent", "password"));
    }

    #[test]
    fn test_token_generation_and_verification() {
        let auth = JwtAuth::new("test_secret".to_string(), 3600);
        
        let token = auth.generate_access_token("admin", "admin")
            .expect("Failed to generate access token in test");
        let claims = auth.verify_access_token(&token)
            .expect("Failed to verify access token in test");
        
        assert_eq!(claims.sub, "admin");
        assert_eq!(claims.role, "admin");
        assert_eq!(claims.token_type, "access");
    }
}
