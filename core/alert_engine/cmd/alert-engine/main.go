// Alert Engine - Two-Stage Threat Detection from 3D Tracks
//
// Subscribes to: events.track3d.>
// Publishes to: events.alert.<site>
//
// Architecture:
// - Stage 1: Crowd-level analytics + Individual threat detection (geometry-based)
// - Stage 2: Advanced ML methods (ReID, behavior prediction) - future
//
// Features:
// - 22 core analytic events (movement, spatial, temporal, interaction)
// - Crowd density and flow analysis
// - Individual threat isolation and elevation
// - Priority-based alert routing
// - Debouncing and deduplication

package main

import (
	"context"
	"encoding/json"
	"flag"
	"fmt"
	"math"
	"os"
	"os/signal"
	"sync"
	"syscall"
	"time"

	"sentinel/alert-engine/pkg/rules"

	"github.com/nats-io/nats.go"
	"github.com/rs/zerolog"
	"github.com/rs/zerolog/log"
	"google.golang.org/protobuf/proto"
	"gopkg.in/yaml.v3"
)

// Configuration
type Config struct {
	NATSUrl         string                    `yaml:"nats_url"`
	SiteID          string                    `yaml:"site_id"`
	CheckInterval   time.Duration             `yaml:"check_interval"`
	TrackTimeout    time.Duration             `yaml:"track_timeout"`
	RuleConfig      map[string]interface{}    `yaml:"rules"`
	Zones           []Zone                    `yaml:"zones"`
	AllowedPaths    []Path                    `yaml:"allowed_paths"`
	ScheduleRules   []ScheduleRule            `yaml:"schedule_rules"`
}

type Zone struct {
	ZoneID  string    `yaml:"zone_id"`
	Name    string    `yaml:"name"`
	Type    string    `yaml:"type"` // "box", "sphere", "polygon"
	Center  []float32 `yaml:"center"`
	Radius  float32   `yaml:"radius"`
	Bounds  []float32 `yaml:"bounds"`
	Timeout int       `yaml:"timeout_seconds"`
}

type Path struct {
	PathID    string      `yaml:"path_id"`
	Name      string      `yaml:"name"`
	Waypoints [][3]float32 `yaml:"waypoints"`
	Width     float32     `yaml:"width"`
}

type ScheduleRule struct {
	Name       string `yaml:"name"`
	StartHour  int    `yaml:"start_hour"`
	EndHour    int    `yaml:"end_hour"`
	DaysOfWeek []int  `yaml:"days_of_week"` // 0=Sunday, 6=Saturday
}

// Alert Engine with integrated two-stage analytics
type AlertEngine struct {
	config         Config
	nc             *nats.Conn
	tracks         map[string]*rules.TrackState
	tracksMu       sync.RWMutex
	integratedEngine *rules.IntegratedAlertEngine
	alertCount     uint64
	ctx            *rules.Context
}

func main() {
	// Parse flags
	configPath := flag.String("config", "alert_config.yaml", "Configuration file path")
	verbose := flag.Bool("v", false, "Verbose logging")
	flag.Parse()

	// Setup logging
	zerolog.TimeFieldFormat = zerolog.TimeFormatUnix
	if *verbose {
		zerolog.SetGlobalLevel(zerolog.DebugLevel)
	} else {
		zerolog.SetGlobalLevel(zerolog.InfoLevel)
	}
	log.Logger = log.Output(zerolog.ConsoleWriter{Out: os.Stdout, TimeFormat: time.RFC3339})

	log.Info().Msg("🚀 Starting Alert Engine")

	// Load configuration
	config, err := loadConfig(*configPath)
	if err != nil {
		log.Fatal().Err(err).Msg("Failed to load configuration")
	}

	// Create context with zones, paths, and schedules
	ctx := &rules.Context{
		SiteID:        config.SiteID,
		Zones:         convertZones(config.Zones),
		AllowedPaths:  convertPaths(config.AllowedPaths),
		ScheduleRules: convertScheduleRules(config.ScheduleRules),
	}

	// Create integrated alert engine with all 22 core events
	integratedEngine := rules.NewIntegratedAlertEngine(config.RuleConfig)

	// Create alert engine
	engine := &AlertEngine{
		config:           config,
		tracks:           make(map[string]*rules.TrackState),
		integratedEngine: integratedEngine,
		ctx:              ctx,
	}

	// Connect to NATS
	log.Info().Str("url", config.NATSUrl).Msg("Connecting to NATS")
	nc, err := nats.Connect(config.NATSUrl)
	if err != nil {
		log.Fatal().Err(err).Msg("Failed to connect to NATS")
	}
	defer nc.Close()
	engine.nc = nc

	log.Info().Msg("✅ Connected to NATS")

	// Subscribe to tracks
	subject := fmt.Sprintf("events.track3d.%s.>", config.SiteID)
	log.Info().Str("subject", subject).Msg("Subscribing to tracks")

	_, err = nc.Subscribe(subject, engine.handleTrack)
	if err != nil {
		log.Fatal().Err(err).Msg("Failed to subscribe to tracks")
	}

	// Start background checker
	ctx, cancel := context.WithCancel(context.Background())
	defer cancel()

	go engine.backgroundChecker(ctx)

	log.Info().Msg("🔄 Alert engine running")

	// Wait for interrupt
	sigChan := make(chan os.Signal, 1)
	signal.Notify(sigChan, syscall.SIGINT, syscall.SIGTERM)
	<-sigChan

	log.Info().Msg("Shutting down...")
}

// Load configuration from YAML
func loadConfig(path string) (Config, error) {
	var config Config

	// Set defaults
	config.NATSUrl = "nats://localhost:4222"
	config.SiteID = "site0"
	config.CheckInterval = 1 * time.Second
	config.TrackTimeout = 5 * time.Second
	config.RuleConfig = make(map[string]interface{})

	// Default rule configurations (all enabled with reasonable defaults)
	config.RuleConfig["loitering"] = map[string]interface{}{
		"enabled":      true,
		"max_speed":    0.5,  // m/s
		"min_duration": 30,   // seconds
		"radius":       2.0,  // meters
	}

	config.RuleConfig["intrusion"] = map[string]interface{}{
		"enabled": true,
	}

	config.RuleConfig["crowd_density"] = map[string]interface{}{
		"enabled":     true,
		"threshold":   0.8,  // people per m²
		"min_people":  5,
	}

	// Try to load from file
	data, err := os.ReadFile(path)
	if err != nil {
		log.Warn().Err(err).Msg("Config file not found, using defaults")
		return config, nil
	}

	err = yaml.Unmarshal(data, &config)
	if err != nil {
		return config, fmt.Errorf("failed to parse config: %w", err)
	}

	return config, nil
}

// Converter functions for config types
func convertZones(zones []Zone) []rules.Zone {
	result := make([]rules.Zone, len(zones))
	for i, z := range zones {
		result[i] = rules.Zone{
			ZoneID:  z.ZoneID,
			Name:    z.Name,
			Type:    z.Type,
			Center:  [3]float32{z.Center[0], z.Center[1], z.Center[2]},
			Radius:  z.Radius,
			Bounds:  z.Bounds,
			Timeout: z.Timeout,
		}
	}
	return result
}

func convertPaths(paths []Path) []rules.AllowedPath {
	result := make([]rules.AllowedPath, len(paths))
	for i, p := range paths {
		result[i] = rules.AllowedPath{
			PathID:    p.PathID,
			Name:      p.Name,
			Waypoints: p.Waypoints,
			Width:     p.Width,
		}
	}
	return result
}

func convertScheduleRules(schedules []ScheduleRule) []rules.ScheduleRule {
	result := make([]rules.ScheduleRule, len(schedules))
	for i, s := range schedules {
		result[i] = rules.ScheduleRule{
			Name:       s.Name,
			StartHour:  s.StartHour,
			EndHour:    s.EndHour,
			DaysOfWeek: s.DaysOfWeek,
		}
	}
	return result
}

// Handle incoming track
func (e *AlertEngine) handleTrack(m *nats.Msg) {
	// Parse track (simplified - in production use protobuf)
	var trackData map[string]interface{}
	if err := json.Unmarshal(m.Data, &trackData); err != nil {
		log.Error().Err(err).Msg("Failed to parse track")
		return
	}

	trackID, ok := trackData["track_id"].(string)
	if !ok {
		return
	}

	// Extract position and velocity
	var pos, vel [3]float32
	if posData, ok := trackData["position"].([]interface{}); ok && len(posData) == 3 {
		pos[0] = float32(posData[0].(float64))
		pos[1] = float32(posData[1].(float64))
		pos[2] = float32(posData[2].(float64))
	}
	if velData, ok := trackData["velocity"].([]interface{}); ok && len(velData) == 3 {
		vel[0] = float32(velData[0].(float64))
		vel[1] = float32(velData[1].(float64))
		vel[2] = float32(velData[2].(float64))
	}

	// Calculate speed
	speed := float32(math.Sqrt(float64(vel[0]*vel[0] + vel[1]*vel[1] + vel[2]*vel[2])))

	// Update track state
	e.tracksMu.Lock()
	defer e.tracksMu.Unlock()

	track, exists := e.tracks[trackID]
	if !exists {
		track = &rules.TrackState{
			TrackID:         trackID,
			Class:           trackData["class"].(string),
			FirstSeen:       time.Now(),
			PositionHistory: make([][3]float32, 0, 100),
			VelocityHistory: make([][3]float32, 0, 100),
			Active:          true,
		}
		e.tracks[trackID] = track
		log.Debug().Str("track_id", trackID).Msg("New track")
	}

	track.Position = pos
	track.Velocity = vel
	track.Speed = speed
	track.LastUpdate = time.Now()
	track.PositionHistory = append(track.PositionHistory, pos)
	track.VelocityHistory = append(track.VelocityHistory, vel)

	// Keep last 100 positions/velocities
	if len(track.PositionHistory) > 100 {
		track.PositionHistory = track.PositionHistory[1:]
	}
	if len(track.VelocityHistory) > 100 {
		track.VelocityHistory = track.VelocityHistory[1:]
	}

	// NOTE: Checks run in background via backgroundChecker
	// Individual track updates are stored, batch processed for efficiency
}

// Background checker for time-based rules
func (e *AlertEngine) backgroundChecker(ctx context.Context) {
	ticker := time.NewTicker(e.config.CheckInterval)
	defer ticker.Stop()

	for {
		select {
		case <-ctx.Done():
			return
		case <-ticker.C:
			e.runChecks()
		}
	}
}

// Run all checks using integrated two-stage analytics
func (e *AlertEngine) runChecks() {
	e.tracksMu.Lock()
	defer e.tracksMu.Unlock()

	now := time.Now()

	// Clean up old tracks
	for trackID, track := range e.tracks {
		if now.Sub(track.LastUpdate) > e.config.TrackTimeout {
			track.Active = false
			log.Debug().Str("track_id", trackID).Msg("Track timeout")
		}
	}

	// Count active tracks
	activeCount := 0
	for _, track := range e.tracks {
		if track.Active {
			activeCount++
		}
	}

	if activeCount == 0 {
		return
	}

	// STAGE 1: Run integrated two-stage analytics
	// - Crowd-level analysis
	// - Individual threat detection (22 core events)
	// - Threat elevation
	alerts := e.integratedEngine.ProcessTracks(e.tracks, e.ctx)

	log.Debug().
		Int("active_tracks", activeCount).
		Int("alerts", len(alerts)).
		Msg("Processing cycle complete")

	// Publish all alerts
	for _, alert := range alerts {
		e.publishAlert(alert)
	}

	// Cleanup inactive threat profiles
	e.integratedEngine.CleanupInactiveTracks(e.config.TrackTimeout)

	// Log threat summary
	threatCount := e.integratedEngine.GetActiveThreatCount()
	if threatCount > 0 {
		log.Info().
			Int("active_threats", threatCount).
			Msg("🎯 Active threats being tracked")
	}
}

// Publish alert to NATS (updated for new Alert struct)
func (e *AlertEngine) publishAlert(alert *rules.Alert) {
	e.alertCount++

	// Convert to JSON-friendly format
	alertData := map[string]interface{}{
		"alert_id":    alert.AlertID,
		"alert_type":  alert.AlertType,
		"severity":    alert.Severity,
		"description": alert.Description,
		"timestamp":   alert.Timestamp.Unix(),
		"track_ids":   alert.TrackIDs,
		"metadata":    alert.Metadata,
		"site_id":     e.config.SiteID,
	}

	data, err := json.Marshal(alertData)
	if err != nil {
		log.Error().Err(err).Msg("Failed to marshal alert")
		return
	}

	subject := fmt.Sprintf("events.alert.%s", e.config.SiteID)
	if err := e.nc.Publish(subject, data); err != nil {
		log.Error().Err(err).Msg("Failed to publish alert")
		return
	}

	// Get category from metadata for better logging
	category := "individual"
	if cat, ok := alert.Metadata["category"].(string); ok {
		category = cat
	}

	log.Info().
		Str("type", alert.AlertType).
		Str("severity", alert.Severity).
		Str("category", category).
		Int("track_count", len(alert.TrackIDs)).
		Msg("🚨 Alert published")
}

// Helper functions (moved to rules package, kept here for compatibility)

func distance3D(a, b [3]float32) float32 {
	dx := a[0] - b[0]
	dy := a[1] - b[1]
	dz := a[2] - b[2]
	return float32(math.Sqrt(float64(dx*dx + dy*dy + dz*dz)))
}
