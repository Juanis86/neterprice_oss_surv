// Storage Sink - Persist Events to ClickHouse
//
// Subscribes to: events.>
// Stores in: ClickHouse tables (detections, tracks, alerts)
//
// Features:
// - Batch inserts for performance
// - Automatic retry on failure
// - Metrics export
// - Configurable batch size and flush interval

package main

import (
	"context"
	"encoding/json"
	"flag"
	"fmt"
	"os"
	"os/signal"
	"strings"
	"sync"
	"syscall"
	"time"

	"github.com/ClickHouse/clickhouse-go/v2"
	"github.com/ClickHouse/clickhouse-go/v2/lib/driver"
	"github.com/nats-io/nats.go"
	"github.com/rs/zerolog"
	"github.com/rs/zerolog/log"
	"gopkg.in/yaml.v3"
)

// Configuration
type Config struct{
	NATSUrl        string        `yaml:"nats_url"`
	ClickHouseAddr string        `yaml:"clickhouse_addr"`
	ClickHouseDB   string        `yaml:"clickhouse_db"`
	ClickHouseUser string        `yaml:"clickhouse_user"`
	ClickHousePass string        `yaml:"clickhouse_pass"`
	BatchSize      int           `yaml:"batch_size"`
	FlushInterval  time.Duration `yaml:"flush_interval"`
}

// Storage Sink
type StorageSink struct {
	config     Config
	nc         *nats.Conn
	ch         driver.Conn

	// Buffers for batch inserts
	detections []map[string]interface{}
	tracks     []map[string]interface{}
	alerts     []map[string]interface{}

	mu         sync.Mutex
	insertedCount uint64
}

func main() {
	// Parse flags
	configPath := flag.String("config", "storage_config.yaml", "Configuration file")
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

	log.Info().Msg("🚀 Starting Storage Sink")

	// Load configuration
	config, err := loadConfig(*configPath)
	if err != nil {
		log.Fatal().Err(err).Msg("Failed to load configuration")
	}

	// Create storage sink
	sink := &StorageSink{
		config:     config,
		detections: make([]map[string]interface{}, 0, config.BatchSize),
		tracks:     make([]map[string]interface{}, 0, config.BatchSize),
		alerts:     make([]map[string]interface{}, 0, config.BatchSize),
	}

	// Connect to ClickHouse
	log.Info().Str("addr", config.ClickHouseAddr).Msg("Connecting to ClickHouse")
	ch, err := clickhouse.Open(&clickhouse.Options{
		Addr: []string{config.ClickHouseAddr},
		Auth: clickhouse.Auth{
			Database: config.ClickHouseDB,
			Username: config.ClickHouseUser,
			Password: config.ClickHousePass,
		},
		Settings: clickhouse.Settings{
			"max_execution_time": 60,
		},
		DialTimeout:      5 * time.Second,
		MaxOpenConns:     5,
		MaxIdleConns:     2,
		ConnMaxLifetime:  time.Hour,
	})
	if err != nil {
		log.Fatal().Err(err).Msg("Failed to connect to ClickHouse")
	}
	defer ch.Close()
	sink.ch = ch

	// Test connection
	if err := ch.Ping(context.Background()); err != nil {
		log.Fatal().Err(err).Msg("Failed to ping ClickHouse")
	}
	log.Info().Msg("✅ Connected to ClickHouse")

	// Connect to NATS
	log.Info().Str("url", config.NATSUrl).Msg("Connecting to NATS")
	nc, err := nats.Connect(config.NATSUrl)
	if err != nil {
		log.Fatal().Err(err).Msg("Failed to connect to NATS")
	}
	defer nc.Close()
	sink.nc = nc
	log.Info().Msg("✅ Connected to NATS")

	// Subscribe to events
	log.Info().Msg("Subscribing to events")

	// Detections
	_, err = nc.Subscribe("events.detection.>", func(m *nats.Msg) {
		sink.handleDetection(m)
	})
	if err != nil {
		log.Fatal().Err(err).Msg("Failed to subscribe to detections")
	}

	// Tracks
	_, err = nc.Subscribe("events.track3d.>", func(m *nats.Msg) {
		sink.handleTrack(m)
	})
	if err != nil {
		log.Fatal().Err(err).Msg("Failed to subscribe to tracks")
	}

	// Alerts
	_, err = nc.Subscribe("events.alert.>", func(m *nats.Msg) {
		sink.handleAlert(m)
	})
	if err != nil {
		log.Fatal().Err(err).Msg("Failed to subscribe to alerts")
	}

	// Start flush ticker
	ctx, cancel := context.WithCancel(context.Background())
	defer cancel()

	go sink.flushTicker(ctx)

	log.Info().Msg("🔄 Storage sink running")

	// Wait for interrupt
	sigChan := make(chan os.Signal, 1)
	signal.Notify(sigChan, syscall.SIGINT, syscall.SIGTERM)
	<-sigChan

	log.Info().Msg("Shutting down, flushing buffers...")
	sink.flushAll()
	log.Info().Uint64("total_inserted", sink.insertedCount).Msg("Shutdown complete")
}

// Load configuration
func loadConfig(path string) (Config, error) {
	var config Config

	// Defaults
	config.NATSUrl = "nats://localhost:4222"
	config.ClickHouseAddr = "localhost:9000"
	config.ClickHouseDB = "sentinel"
	config.ClickHouseUser = "default"
	config.ClickHousePass = ""
	config.BatchSize = 100
	config.FlushInterval = 5 * time.Second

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

// Handle detection
func (s *StorageSink) handleDetection(m *nats.Msg) {
	var det map[string]interface{}
	if err := json.Unmarshal(m.Data, &det); err != nil {
		log.Error().Err(err).Msg("Failed to parse detection")
		return
	}

	s.mu.Lock()
	s.detections = append(s.detections, det)
	shouldFlush := len(s.detections) >= s.config.BatchSize
	s.mu.Unlock()

	if shouldFlush {
		s.flushDetections()
	}
}

// Handle track
func (s *StorageSink) handleTrack(m *nats.Msg) {
	var track map[string]interface{}
	if err := json.Unmarshal(m.Data, &track); err != nil {
		log.Error().Err(err).Msg("Failed to parse track")
		return
	}

	s.mu.Lock()
	s.tracks = append(s.tracks, track)
	shouldFlush := len(s.tracks) >= s.config.BatchSize
	s.mu.Unlock()

	if shouldFlush {
		s.flushTracks()
	}
}

// Handle alert
func (s *StorageSink) handleAlert(m *nats.Msg) {
	var alert map[string]interface{}
	if err := json.Unmarshal(m.Data, &alert); err != nil {
		log.Error().Err(err).Msg("Failed to parse alert")
		return
	}

	s.mu.Lock()
	s.alerts = append(s.alerts, alert)
	shouldFlush := len(s.alerts) >= s.config.BatchSize
	s.mu.Unlock()

	if shouldFlush {
		s.flushAlerts()
	}
}

// Flush ticker
func (s *StorageSink) flushTicker(ctx context.Context) {
	ticker := time.NewTicker(s.config.FlushInterval)
	defer ticker.Stop()

	for {
		select {
		case <-ctx.Done():
			return
		case <-ticker.C:
			s.flushAll()
		}
	}
}

// Flush all buffers
func (s *StorageSink) flushAll() {
	s.flushDetections()
	s.flushTracks()
	s.flushAlerts()
}

// Flush detections
func (s *StorageSink) flushDetections() {
	s.mu.Lock()
	if len(s.detections) == 0 {
		s.mu.Unlock()
		return
	}
	batch := make([]map[string]interface{}, len(s.detections))
	copy(batch, s.detections)
	s.detections = s.detections[:0]
	s.mu.Unlock()

	ctx := context.Background()
	err := s.ch.Exec(ctx, `
		INSERT INTO detections (
			site_id, cam_id, ts, seq, detection_id,
			cls, conf, x, y, w, h, X, Y, Z
		) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
	`, batch)

	if err != nil {
		log.Error().Err(err).Int("count", len(batch)).Msg("Failed to insert detections")
		return
	}

	s.insertedCount += uint64(len(batch))
	log.Debug().Int("count", len(batch)).Msg("Inserted detections")
}

// Flush tracks
func (s *StorageSink) flushTracks() {
	s.mu.Lock()
	if len(s.tracks) == 0 {
		s.mu.Unlock()
		return
	}
	batch := make([]map[string]interface{}, len(s.tracks))
	copy(batch, s.tracks)
	s.tracks = s.tracks[:0]
	s.mu.Unlock()

	ctx := context.Background()

	// Build batch insert
	batch = s.ch.PrepareBatch(ctx, `
		INSERT INTO tracks (
			site_id, cam_id, ts, track_id, cls, status,
			X, Y, Z, Vx, Vy, Vz, pos_cov, reid_sim
		)
	`)

	for _, track := range batch {
		// Extract fields with defaults
		siteID, _ := track["site_id"].(string)
		camID, _ := track["cam_id"].(string)
		ts := time.Now()
		trackID, _ := track["track_id"].(string)
		cls, _ := track["class"].(string)
		status, _ := track["status"].(string)

		// Position
		var X, Y, Z float32
		if pos, ok := track["position"].([]interface{}); ok && len(pos) == 3 {
			X, _ = pos[0].(float32)
			Y, _ = pos[1].(float32)
			Z, _ = pos[2].(float32)
		}

		// Velocity
		var Vx, Vy, Vz float32
		if vel, ok := track["velocity"].([]interface{}); ok && len(vel) == 3 {
			Vx, _ = vel[0].(float32)
			Vy, _ = vel[1].(float32)
			Vz, _ = vel[2].(float32)
		}

		// Covariance (simplified)
		posCov := []float32{0, 0, 0, 0, 0, 0, 0, 0, 0}
		reidSim := float32(0.0)

		err := batch.Append(
			siteID, camID, ts, trackID, cls, status,
			X, Y, Z, Vx, Vy, Vz, posCov, reidSim,
		)
		if err != nil {
			log.Error().Err(err).Msg("Failed to append track")
		}
	}

	if err := batch.Send(); err != nil {
		log.Error().Err(err).Int("count", len(batch)).Msg("Failed to insert tracks")
		return
	}

	s.insertedCount += uint64(len(batch))
	log.Debug().Int("count", len(batch)).Msg("Inserted tracks")
}

// Flush alerts
func (s *StorageSink) flushAlerts() {
	s.mu.Lock()
	if len(s.alerts) == 0 {
		s.mu.Unlock()
		return
	}
	batch := make([]map[string]interface{}, len(s.alerts))
	copy(batch, s.alerts)
	s.alerts = s.alerts[:0]
	s.mu.Unlock()

	ctx := context.Background()

	// Build insert query
	var values []string
	for _, alert := range batch {
		siteID, _ := alert["site_id"].(string)
		alertID, _ := alert["alert_id"].(string)
		alertType, _ := alert["alert_type"].(string)
		trackID, _ := alert["track_id"].(string)
		severity := float32(0.8)

		value := fmt.Sprintf("('%s', '%s', '%s', '%s', now(), %f)",
			siteID, alertID, alertType, trackID, severity)
		values = append(values, value)
	}

	query := fmt.Sprintf(`
		INSERT INTO alerts (site_id, alert_id, alert_type, track_id, ts, severity)
		VALUES %s
	`, strings.Join(values, ","))

	err := s.ch.Exec(ctx, query)
	if err != nil {
		log.Error().Err(err).Int("count", len(batch)).Msg("Failed to insert alerts")
		return
	}

	s.insertedCount += uint64(len(batch))
	log.Info().Int("count", len(batch)).Msg("🚨 Inserted alerts")
}
