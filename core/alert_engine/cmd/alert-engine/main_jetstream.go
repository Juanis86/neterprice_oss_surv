// Alert Engine - Two-Stage Threat Detection with JetStream
//
// Subscribes to: EVENTS_DETECTION stream (events.detection.>)
// Publishes to: EVENTS_ALERT stream (events.alert.<site>)
//
// JetStream Features:
// - Durable pull-based consumer with explicit ACK/NAK
// - Message deduplication via sequence tracking
// - Guaranteed delivery with at-least-once semantics
// - Replay capability from specific sequence
// - Flow control and backpressure handling
//
// Architecture:
// - Stage 1: Crowd-level analytics + Individual threat detection (geometry-based)
// - Stage 2: Advanced ML methods (ReID, behavior prediction) - future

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
	"gopkg.in/yaml.v3"
)

// Configuration with JetStream support
type Config struct {
	NATSUrl       string        `yaml:"nats_url"`
	NATSUser      string        `yaml:"nats_user"`
	NATSPassword  string        `yaml:"nats_password"`
	SiteID        string        `yaml:"site_id"`
	JetStream     JSConfig      `yaml:"jetstream"`
	CheckInterval time.Duration `yaml:"check_interval"`
	TrackTimeout  time.Duration `yaml:"track_timeout"`
	RuleConfig    map[string]interface{} `yaml:"rules"`
	Zones         []Zone        `yaml:"zones"`
	AllowedPaths  []Path        `yaml:"allowed_paths"`
	ScheduleRules []ScheduleRule `yaml:"schedule_rules"`
}

// JetStream configuration
type JSConfig struct {
	Enabled       bool          `yaml:"enabled"`
	StreamName    string        `yaml:"stream_name"`
	ConsumerName  string        `yaml:"consumer_name"`
	BatchSize     int           `yaml:"batch_size"`
	MaxWait       time.Duration `yaml:"max_wait"`
	AckWait       time.Duration `yaml:"ack_wait"`
	MaxDeliver    int           `yaml:"max_deliver"`
	MaxAckPending int           `yaml:"max_ack_pending"`
}

type Zone struct {
	ZoneID  string    `yaml:"zone_id"`
	Name    string    `yaml:"name"`
	Type    string    `yaml:"type"`
	Center  []float32 `yaml:"center"`
	Radius  float32   `yaml:"radius"`
	Bounds  []float32 `yaml:"bounds"`
	Timeout int       `yaml:"timeout_seconds"`
}

type Path struct {
	PathID    string       `yaml:"path_id"`
	Name      string       `yaml:"name"`
	Waypoints [][3]float32 `yaml:"waypoints"`
	Width     float32      `yaml:"width"`
}

type ScheduleRule struct {
	Name       string `yaml:"name"`
	StartHour  int    `yaml:"start_hour"`
	EndHour    int    `yaml:"end_hour"`
	DaysOfWeek []int  `yaml:"days_of_week"`
}

// Alert Engine with JetStream integration
type AlertEngine struct {
	config           Config
	nc               *nats.Conn
	js               nats.JetStreamContext
	tracks           map[string]*rules.TrackState
	tracksMu         sync.RWMutex
	processedSeq     map[string]uint64  // Track processed sequences for deduplication
	processedSeqMu   sync.RWMutex
	integratedEngine *rules.IntegratedAlertEngine
	alertCount       uint64
	ctx              *rules.Context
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

	log.Info().Msg("🚀 Starting Alert Engine (JetStream Edition)")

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

	// Create integrated alert engine
	integratedEngine := rules.NewIntegratedAlertEngine(config.RuleConfig)

	// Create alert engine
	engine := &AlertEngine{
		config:           config,
		tracks:           make(map[string]*rules.TrackState),
		processedSeq:     make(map[string]uint64),
		integratedEngine: integratedEngine,
		ctx:              ctx,
	}

	// Connect to NATS with enhanced options
	log.Info().
		Str("url", config.NATSUrl).
		Str("user", config.NATSUser).
		Msg("Connecting to NATS")

	nc, err := nats.Connect(
		config.NATSUrl,
		nats.UserInfo(config.NATSUser, config.NATSPassword),
		nats.Name("alert-engine-"+config.SiteID),
		nats.MaxReconnects(-1),
		nats.ReconnectWait(2*time.Second),
		nats.DisconnectErrHandler(func(nc *nats.Conn, err error) {
			if err != nil {
				log.Warn().Err(err).Msg("NATS disconnected")
			}
		}),
		nats.ReconnectHandler(func(nc *nats.Conn) {
			log.Info().Msg("NATS reconnected")
		}),
		nats.ErrorHandler(func(nc *nats.Conn, sub *nats.Subscription, err error) {
			log.Error().Err(err).Msg("NATS async error")
		}),
	)
	if err != nil {
		log.Fatal().Err(err).Msg("Failed to connect to NATS")
	}
	defer nc.Close()
	engine.nc = nc

	log.Info().Msg("✅ Connected to NATS")

	// Create JetStream context if enabled
	if config.JetStream.Enabled {
		log.Info().Msg("Enabling JetStream")
		js, err := nc.JetStream(nats.PublishAsyncMaxPending(256))
		if err != nil {
			log.Fatal().Err(err).Msg("Failed to create JetStream context")
		}
		engine.js = js
		log.Info().Msg("✅ JetStream enabled")

		// Run JetStream consumer
		if err := engine.runJetStreamConsumer(); err != nil {
			log.Fatal().Err(err).Msg("Failed to start JetStream consumer")
		}
	} else {
		// Fallback to basic NATS Core subscription
		log.Warn().Msg("JetStream disabled, using NATS Core (not recommended for production)")
		subject := fmt.Sprintf("events.track3d.%s.>", config.SiteID)
		_, err = nc.Subscribe(subject, engine.handleTrackLegacy)
		if err != nil {
			log.Fatal().Err(err).Msg("Failed to subscribe")
		}
	}

	// Start background checker
	appCtx, cancel := context.WithCancel(context.Background())
	defer cancel()

	go engine.backgroundChecker(appCtx)

	log.Info().Msg("🔄 Alert engine running")

	// Wait for interrupt
	sigChan := make(chan os.Signal, 1)
	signal.Notify(sigChan, syscall.SIGINT, syscall.SIGTERM)
	<-sigChan

	log.Info().Msg("Shutting down gracefully...")
	cancel()
	time.Sleep(1 * time.Second)
}

// Run JetStream pull-based consumer
func (e *AlertEngine) runJetStreamConsumer() error {
	cfg := e.config.JetStream

	log.Info().
		Str("stream", cfg.StreamName).
		Str("consumer", cfg.ConsumerName).
		Int("batch_size", cfg.BatchSize).
		Dur("max_wait", cfg.MaxWait).
		Msg("Creating JetStream pull subscription")

	// Create pull subscription with durable consumer
	sub, err := e.js.PullSubscribe(
		"events.detection.>",
		cfg.ConsumerName,
		nats.Durable(cfg.ConsumerName),
		nats.ManualAck(),
		nats.AckWait(cfg.AckWait),
		nats.MaxDeliver(cfg.MaxDeliver),
		nats.MaxAckPending(cfg.MaxAckPending),
		nats.DeliverAll(), // Start from beginning on first run
	)
	if err != nil {
		return fmt.Errorf("failed to create pull subscription: %w", err)
	}

	log.Info().Msg("✅ JetStream consumer created")

	// Start message fetcher goroutine
	go e.messageFetcher(sub)

	return nil
}

// Message fetcher - pulls messages in batches
func (e *AlertEngine) messageFetcher(sub *nats.Subscription) {
	cfg := e.config.JetStream
	consecutiveErrors := 0
	maxConsecutiveErrors := 5

	for {
		// Fetch batch of messages
		msgs, err := sub.Fetch(cfg.BatchSize, nats.MaxWait(cfg.MaxWait))
		if err != nil {
			if err == nats.ErrTimeout {
				// No messages available - this is normal
				consecutiveErrors = 0
				continue
			}

			consecutiveErrors++
			log.Error().
				Err(err).
				Int("consecutive_errors", consecutiveErrors).
				Msg("Failed to fetch messages")

			if consecutiveErrors >= maxConsecutiveErrors {
				log.Fatal().Msg("Too many consecutive fetch errors, terminating")
			}

			time.Sleep(1 * time.Second)
			continue
		}

		consecutiveErrors = 0

		// Process batch
		for _, msg := range msgs {
			if err := e.processTrackMessage(msg); err != nil {
				log.Error().
					Err(err).
					Str("subject", msg.Subject).
					Msg("Failed to process message, sending NAK")
				msg.Nak() // Negative ACK - message will be redelivered
			} else {
				msg.Ack() // Positive ACK - message processed successfully
			}
		}

		log.Debug().
			Int("batch_size", len(msgs)).
			Msg("Processed message batch")
	}
}

// Process track message with JetStream features
func (e *AlertEngine) processTrackMessage(m *nats.Msg) error {
	// Parse track data
	var trackData map[string]interface{}
	if err := json.Unmarshal(m.Data, &trackData); err != nil {
		return fmt.Errorf("failed to parse track: %w", err)
	}

	// Extract track ID
	trackID, ok := trackData["track_id"].(string)
	if !ok {
		return fmt.Errorf("missing track_id")
	}

	// Get message metadata for deduplication
	meta, err := m.Metadata()
	if err != nil {
		log.Warn().Err(err).Msg("Failed to get message metadata")
		// Continue processing even if metadata is unavailable
	} else {
		// Check for duplicate using stream sequence
		e.processedSeqMu.RLock()
		if lastSeq, exists := e.processedSeq[trackID]; exists {
			if meta.Sequence.Stream <= lastSeq {
				e.processedSeqMu.RUnlock()
				log.Debug().
					Str("track_id", trackID).
					Uint64("seq", meta.Sequence.Stream).
					Uint64("last_seq", lastSeq).
					Msg("Skipping duplicate message")
				return nil // Already processed, skip
			}
		}
		e.processedSeqMu.RUnlock()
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
	e.tracksMu.Unlock()

	// Update processed sequence
	if meta != nil {
		e.processedSeqMu.Lock()
		e.processedSeq[trackID] = meta.Sequence.Stream
		e.processedSeqMu.Unlock()
	}

	return nil
}

// Legacy handler for NATS Core (backward compatibility)
func (e *AlertEngine) handleTrackLegacy(m *nats.Msg) {
	if err := e.processTrackMessage(m); err != nil {
		log.Error().Err(err).Msg("Failed to process track (legacy)")
	}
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

	// Run integrated two-stage analytics
	alerts := e.integratedEngine.ProcessTracks(e.tracks, e.ctx)

	log.Debug().
		Int("active_tracks", activeCount).
		Int("alerts", len(alerts)).
		Msg("Processing cycle complete")

	// Publish all alerts
	for _, alert := range alerts {
		if err := e.publishAlert(alert); err != nil {
			log.Error().Err(err).Msg("Failed to publish alert")
		}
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

// Publish alert with JetStream deduplication
func (e *AlertEngine) publishAlert(alert *rules.Alert) error {
	e.alertCount++

	// Convert to JSON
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
		return fmt.Errorf("failed to marshal alert: %w", err)
	}

	subject := fmt.Sprintf("events.alert.%s", e.config.SiteID)

	// Publish with JetStream if enabled
	if e.config.JetStream.Enabled && e.js != nil {
		// Generate message ID for deduplication
		msgID := fmt.Sprintf("%s-%s-%d", alert.AlertID, e.config.SiteID, alert.Timestamp.UnixNano())

		_, err := e.js.Publish(subject, data,
			nats.MsgId(msgID),
			nats.ExpectStream("EVENTS_ALERT"),
		)
		if err != nil {
			return fmt.Errorf("failed to publish to JetStream: %w", err)
		}
	} else {
		// Fallback to basic NATS Core
		if err := e.nc.Publish(subject, data); err != nil {
			return fmt.Errorf("failed to publish to NATS Core: %w", err)
		}
	}

	// Log alert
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

	return nil
}

// Load configuration from YAML
func loadConfig(path string) (Config, error) {
	var config Config

	// Set defaults
	config.NATSUrl = "nats://localhost:4222"
	config.NATSUser = "alert_engine"
	config.NATSPassword = "alert_eng_2025_temp"
	config.SiteID = "site0"
	config.CheckInterval = 1 * time.Second
	config.TrackTimeout = 5 * time.Second
	config.RuleConfig = make(map[string]interface{})

	// JetStream defaults
	config.JetStream = JSConfig{
		Enabled:       true,
		StreamName:    "EVENTS_DETECTION",
		ConsumerName:  "alert_engine",
		BatchSize:     10,
		MaxWait:       5 * time.Second,
		AckWait:       30 * time.Second,
		MaxDeliver:    5,
		MaxAckPending: 1000,
	}

	// Default rule configurations
	config.RuleConfig["loitering"] = map[string]interface{}{
		"enabled":      true,
		"max_speed":    0.5,
		"min_duration": 30,
		"radius":       2.0,
	}
	config.RuleConfig["intrusion"] = map[string]interface{}{
		"enabled": true,
	}
	config.RuleConfig["crowd_density"] = map[string]interface{}{
		"enabled":    true,
		"threshold":  0.8,
		"min_people": 5,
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

	log.Info().
		Str("nats_url", config.NATSUrl).
		Str("site_id", config.SiteID).
		Bool("jetstream_enabled", config.JetStream.Enabled).
		Msg("Configuration loaded")

	return config, nil
}

// Converter functions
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
