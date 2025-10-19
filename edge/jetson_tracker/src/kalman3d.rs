/// 3D Kalman Filter for multi-object tracking
///
/// State vector: [x, y, z, vx, vy, vz]
/// - (x, y, z): 3D position in world coordinates (meters)
/// - (vx, vy, vz): 3D velocity (m/s)
///
/// Measurement vector: [x, y, z]
/// - Direct 3D position measurements from stereo/depth

use nalgebra as na;
use nalgebra::{Matrix6, Matrix6x3, Vector3, Vector6};

/// 3D Kalman Filter for constant velocity model
#[derive(Debug, Clone)]
pub struct Kalman3D {
    /// State vector [x, y, z, vx, vy, vz]
    pub state: Vector6<f32>,

    /// State covariance matrix (6x6)
    pub covariance: Matrix6<f32>,

    /// Process noise covariance (6x6)
    process_noise: Matrix6<f32>,

    /// Measurement noise covariance (3x3)
    measurement_noise: na::Matrix3<f32>,

    /// State transition matrix F (6x6)
    transition: Matrix6<f32>,

    /// Measurement matrix H (3x6)
    measurement_matrix: Matrix6x3<f32>,

    /// Time step (seconds)
    dt: f32,
}

impl Kalman3D {
    /// Create new Kalman filter with initial position
    pub fn new(initial_pos: Vector3<f32>, dt: f32) -> Self {
        // Initial state: position + zero velocity
        let state = Vector6::new(
            initial_pos.x,
            initial_pos.y,
            initial_pos.z,
            0.0,
            0.0,
            0.0,
        );

        // Initial covariance: high uncertainty
        let mut covariance = Matrix6::identity();
        covariance[(0, 0)] = 1.0; // x
        covariance[(1, 1)] = 1.0; // y
        covariance[(2, 2)] = 1.0; // z
        covariance[(3, 3)] = 10.0; // vx
        covariance[(4, 4)] = 10.0; // vy
        covariance[(5, 5)] = 10.0; // vz

        // State transition matrix F
        // x(t+1) = x(t) + vx(t) * dt
        // vx(t+1) = vx(t)
        let mut transition = Matrix6::identity();
        transition[(0, 3)] = dt; // x += vx * dt
        transition[(1, 4)] = dt; // y += vy * dt
        transition[(2, 5)] = dt; // z += vz * dt

        // Process noise: model uncertainty
        // Higher values = more responsive to changes
        let q_pos = 0.1; // position process noise
        let q_vel = 0.5; // velocity process noise

        let mut process_noise = Matrix6::zeros();
        process_noise[(0, 0)] = q_pos;
        process_noise[(1, 1)] = q_pos;
        process_noise[(2, 2)] = q_pos;
        process_noise[(3, 3)] = q_vel;
        process_noise[(4, 4)] = q_vel;
        process_noise[(5, 5)] = q_vel;

        // Measurement noise: sensor uncertainty
        let r = 0.5; // measurement noise std dev
        let measurement_noise = na::Matrix3::identity() * r * r;

        // Measurement matrix H: we observe [x, y, z]
        // z_measured = H * state
        let mut measurement_matrix = Matrix6x3::zeros();
        measurement_matrix[(0, 0)] = 1.0; // observe x
        measurement_matrix[(1, 1)] = 1.0; // observe y
        measurement_matrix[(2, 2)] = 1.0; // observe z

        Self {
            state,
            covariance,
            process_noise,
            measurement_noise,
            transition,
            measurement_matrix,
            dt,
        }
    }

    /// Predict next state (time update)
    pub fn predict(&mut self) {
        // State prediction: x' = F * x
        self.state = self.transition * self.state;

        // Covariance prediction: P' = F * P * F^T + Q
        self.covariance = self.transition * self.covariance * self.transition.transpose()
            + self.process_noise;
    }

    /// Update with measurement (measurement update)
    pub fn update(&mut self, measurement: Vector3<f32>) {
        // Innovation (residual): y = z - H * x
        let predicted_measurement = self.measurement_matrix.transpose() * self.state;
        let innovation = measurement - predicted_measurement;

        // Innovation covariance: S = H * P * H^T + R
        let innovation_cov = self.measurement_matrix.transpose()
            * self.covariance
            * self.measurement_matrix
            + self.measurement_noise;

        // Kalman gain: K = P * H^T * S^-1
        let innovation_cov_inv = innovation_cov
            .try_inverse()
            .unwrap_or_else(|| na::Matrix3::identity());

        let kalman_gain = self.covariance * self.measurement_matrix * innovation_cov_inv;

        // State update: x = x + K * y
        self.state += kalman_gain * innovation;

        // Covariance update: P = (I - K * H) * P
        let i_minus_kh = Matrix6::identity() - kalman_gain * self.measurement_matrix.transpose();
        self.covariance = i_minus_kh * self.covariance;

        // Ensure covariance stays symmetric and positive definite
        self.covariance = (self.covariance + self.covariance.transpose()) * 0.5;
    }

    /// Get current position estimate
    pub fn position(&self) -> Vector3<f32> {
        Vector3::new(self.state[0], self.state[1], self.state[2])
    }

    /// Get current velocity estimate
    pub fn velocity(&self) -> Vector3<f32> {
        Vector3::new(self.state[3], self.state[4], self.state[5])
    }

    /// Get speed (magnitude of velocity)
    pub fn speed(&self) -> f32 {
        self.velocity().norm()
    }

    /// Get position covariance (uncertainty)
    pub fn position_covariance(&self) -> na::Matrix3<f32> {
        na::Matrix3::new(
            self.covariance[(0, 0)],
            self.covariance[(0, 1)],
            self.covariance[(0, 2)],
            self.covariance[(1, 0)],
            self.covariance[(1, 1)],
            self.covariance[(1, 2)],
            self.covariance[(2, 0)],
            self.covariance[(2, 1)],
            self.covariance[(2, 2)],
        )
    }

    /// Get position uncertainty (trace of position covariance)
    pub fn position_uncertainty(&self) -> f32 {
        self.covariance[(0, 0)] + self.covariance[(1, 1)] + self.covariance[(2, 2)]
    }

    /// Predict position at future time (for trajectory prediction)
    pub fn predict_at(&self, time_ahead: f32) -> Vector3<f32> {
        let pos = self.position();
        let vel = self.velocity();
        pos + vel * time_ahead
    }

    /// Get Mahalanobis distance to a measurement
    /// Used for gating in data association
    pub fn mahalanobis_distance(&self, measurement: Vector3<f32>) -> f32 {
        let predicted = self.measurement_matrix.transpose() * self.state;
        let diff = measurement - predicted;

        let innovation_cov = self.measurement_matrix.transpose()
            * self.covariance
            * self.measurement_matrix
            + self.measurement_noise;

        let inv = innovation_cov
            .try_inverse()
            .unwrap_or_else(|| na::Matrix3::identity());

        (diff.transpose() * inv * diff).sqrt()
    }

    /// Set process noise (Q matrix diagonal)
    pub fn set_process_noise(&mut self, pos_noise: f32, vel_noise: f32) {
        self.process_noise = Matrix6::zeros();
        self.process_noise[(0, 0)] = pos_noise;
        self.process_noise[(1, 1)] = pos_noise;
        self.process_noise[(2, 2)] = pos_noise;
        self.process_noise[(3, 3)] = vel_noise;
        self.process_noise[(4, 4)] = vel_noise;
        self.process_noise[(5, 5)] = vel_noise;
    }

    /// Set measurement noise (R matrix diagonal)
    pub fn set_measurement_noise(&mut self, noise: f32) {
        self.measurement_noise = na::Matrix3::identity() * noise * noise;
    }
}

impl Default for Kalman3D {
    fn default() -> Self {
        Self::new(Vector3::zeros(), 1.0 / 30.0) // 30 FPS default
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn test_kalman_prediction() {
        let mut kf = Kalman3D::new(Vector3::new(0.0, 0.0, 0.0), 0.1);

        // Set initial velocity
        kf.state[3] = 1.0; // vx = 1 m/s
        kf.state[4] = 0.5; // vy = 0.5 m/s
        kf.state[5] = 0.0; // vz = 0

        // Predict 10 steps
        for _ in 0..10 {
            kf.predict();
        }

        // After 1 second, position should be approximately (1, 0.5, 0)
        let pos = kf.position();
        assert!((pos.x - 1.0).abs() < 0.01);
        assert!((pos.y - 0.5).abs() < 0.01);
        assert!(pos.z.abs() < 0.01);
    }

    #[test]
    fn test_kalman_update() {
        let mut kf = Kalman3D::new(Vector3::new(0.0, 0.0, 0.0), 0.1);

        // Measurement at (1, 1, 1)
        kf.update(Vector3::new(1.0, 1.0, 1.0));

        // Position should move towards measurement
        let pos = kf.position();
        assert!(pos.x > 0.5);
        assert!(pos.y > 0.5);
        assert!(pos.z > 0.5);
    }

    #[test]
    fn test_mahalanobis_distance() {
        let kf = Kalman3D::new(Vector3::new(0.0, 0.0, 0.0), 0.1);

        // Close measurement
        let dist1 = kf.mahalanobis_distance(Vector3::new(0.1, 0.1, 0.1));

        // Far measurement
        let dist2 = kf.mahalanobis_distance(Vector3::new(10.0, 10.0, 10.0));

        assert!(dist1 < dist2);
    }
}
