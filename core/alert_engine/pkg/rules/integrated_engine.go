// Integrated Alert Engine - Two-Stage Analytics Approach
//
// Stage 1: Crowd-level analytics + Individual threat detection (geometry-based)
// Stage 2: Advanced ML methods (ReID, behavior prediction, etc.) - future
//
// This module prioritizes:
// 1. Crowd analysis (density, flow, anomalies)
// 2. Individual threat isolation from crowd
// 3. Threat characterization and tracking

package rules

import (
	"fmt"
	"sync"
	"time"
)

// IntegratedAlertEngine manages two-stage analytics
type IntegratedAlertEngine struct {
	registry       *RuleRegistry
	crowdAnalyzer  *CrowdAnalyzer
	threatTracker  *ThreatTracker
	alertHistory   map[string]*AlertRecord
	historyMu      sync.RWMutex
	debounceWindow time.Duration
}

// AlertRecord tracks alert history for debouncing
type AlertRecord struct {
	LastAlertTime time.Time
	AlertCount    int
	Severity      string
}

// CrowdAnalyzer handles crowd-level metrics and patterns
type CrowdAnalyzer struct {
	densityThreshold    float32 // people per m²
	flowThreshold       float32 // m/s average
	areaRadius          float32 // analysis radius in meters
	historicalDensity   []float32
	historicalFlow      []float32
	maxHistorySize      int
}

// ThreatTracker isolates and characterizes individual threats
type ThreatTracker struct {
	activeThreats     map[string]*ThreatProfile
	threatsMu         sync.RWMutex
	elevationRules    map[string]int // event type -> priority score
	minThreatScore    int
}

// ThreatProfile characterizes an individual threat
type ThreatProfile struct {
	TrackID         string
	ThreatScore     int
	EventTypes      []string
	FirstDetected   time.Time
	LastUpdate      time.Time
	Severity        string // LOW, MEDIUM, HIGH, CRITICAL
	Position        [3]float32
	Velocity        [3]float32
	InCrowd         bool
	IsolatedEvents  int // events while isolated
	CrowdEvents     int // events while in crowd
}

// NewIntegratedAlertEngine creates a new two-stage alert engine
func NewIntegratedAlertEngine(config map[string]interface{}) *IntegratedAlertEngine {
	// Initialize registry with all 22 core events
	registry := NewCompleteRegistry()

	// Configure registry from config
	if config != nil {
		for ruleName, ruleConfig := range config {
			if rule := registry.Get(ruleName); rule != nil {
				if cfgMap, ok := ruleConfig.(map[string]interface{}); ok {
					rule.Configure(cfgMap)
				}
			}
		}
	}

	engine := &IntegratedAlertEngine{
		registry:       registry,
		alertHistory:   make(map[string]*AlertRecord),
		debounceWindow: 30 * time.Second,
		crowdAnalyzer: &CrowdAnalyzer{
			densityThreshold:  0.8,  // people per m²
			flowThreshold:     1.5,  // m/s
			areaRadius:        5.0,  // meters
			historicalDensity: make([]float32, 0, 100),
			historicalFlow:    make([]float32, 0, 100),
			maxHistorySize:    100,
		},
		threatTracker: &ThreatTracker{
			activeThreats: make(map[string]*ThreatProfile),
			elevationRules: map[string]int{
				// Critical priority (50+ points)
				"INTRUSION":           50,
				"PERIMETER_BREACH":    50,
				"WEAPONS_DETECTED":    100, // future ML

				// High priority (30-49 points)
				"RUNNING":             30,
				"ERRATIC_MOVEMENT":    30,
				"RAPID_ACCELERATION":  25,
				"WRONG_WAY":           35,
				"TAILGATING":          25,
				"APPROACH":            40,

				// Medium priority (15-29 points)
				"LOITERING":           20,
				"SUDDEN_STOP":         15,
				"DIRECTION_REVERSAL":  15,
				"ENTRY_WITHOUT_EXIT":  20,
				"EXIT_WITHOUT_ENTRY":  20,
				"BOUNDARY_HOVERING":   25,
				"DWELL_TIME":          15,
				"RAPID_ENTRY_EXIT":    20,

				// Low priority (5-14 points)
				"OFF_PATH":            10,
				"AFTER_HOURS":         15,
				"UNUSUAL_VISIT_TIME":  10,
				"TRAJECTORY_ANOMALY":  10,

				// Crowd events (handled separately)
				"CROWD_DENSITY":       5,
				"PROXIMITY_CLUSTER":   5,
				"GROUP_FORMATION":     5,
			},
			minThreatScore: 25, // Threshold for threat elevation
		},
	}

	return engine
}

// ProcessTracks - Main entry point for two-stage analytics
func (e *IntegratedAlertEngine) ProcessTracks(
	tracks map[string]*TrackState,
	ctx *Context,
) []*Alert {

	// STAGE 1A: Crowd-level analysis
	crowdMetrics := e.analyzeCrowd(tracks)

	// STAGE 1B: Run all rule checks on individual tracks
	allAlerts := make([]*Alert, 0)

	for trackID, track := range tracks {
		// Skip inactive tracks
		if !track.Active {
			continue
		}

		// Check all rules for this track
		alerts := e.registry.CheckAll(track, tracks, ctx)

		// Classify alerts: crowd-level vs individual threat
		for _, alert := range alerts {
			// Enrich alert with crowd context
			alert.Metadata["in_crowd"] = crowdMetrics.IsInCrowd(track.Position, tracks)
			alert.Metadata["crowd_density"] = crowdMetrics.LocalDensity(track.Position, tracks)
			alert.Metadata["crowd_flow"] = crowdMetrics.LocalFlow(track.Position, tracks)

			// Update threat tracker
			e.updateThreatProfile(trackID, alert, track, crowdMetrics)

			// Apply debouncing
			if e.shouldEmitAlert(alert) {
				allAlerts = append(allAlerts, alert)
			}
		}
	}

	// STAGE 1C: Generate crowd-level alerts
	crowdAlerts := e.generateCrowdAlerts(crowdMetrics, tracks, ctx)
	allAlerts = append(allAlerts, crowdAlerts...)

	// STAGE 1D: Elevate individual threats based on aggregate score
	threatAlerts := e.generateThreatElevationAlerts(tracks)
	allAlerts = append(allAlerts, threatAlerts...)

	return allAlerts
}

// CrowdMetrics encapsulates crowd-level analytics
type CrowdMetrics struct {
	TotalTracks       int
	AvgDensity        float32
	MaxDensity        float32
	AvgFlow           float32
	MaxFlow           float32
	DensityHotspots   []Hotspot
	FlowBottlenecks   []Bottleneck
	AnomalousRegions  []Region
}

type Hotspot struct {
	Center   [3]float32
	Density  float32
	Count    int
}

type Bottleneck struct {
	Center   [3]float32
	Flow     float32
	Count    int
}

type Region struct {
	Center   [3]float32
	Radius   float32
	Anomaly  string // "density_spike", "flow_reversal", "sudden_stop"
}

// analyzeCrowd performs crowd-level analysis
func (e *IntegratedAlertEngine) analyzeCrowd(tracks map[string]*TrackState) *CrowdMetrics {
	metrics := &CrowdMetrics{
		TotalTracks:      len(tracks),
		DensityHotspots:  make([]Hotspot, 0),
		FlowBottlenecks:  make([]Bottleneck, 0),
		AnomalousRegions: make([]Region, 0),
	}

	if len(tracks) == 0 {
		return metrics
	}

	// Grid-based spatial analysis
	gridSize := float32(5.0) // 5m grid cells
	densityGrid := make(map[[2]int]int)
	flowGrid := make(map[[2]int][]float32)

	for _, track := range tracks {
		if !track.Active {
			continue
		}

		// Grid cell coordinates
		cell := [2]int{
			int(track.Position[0] / gridSize),
			int(track.Position[1] / gridSize),
		}

		// Update density
		densityGrid[cell]++

		// Update flow (speed)
		speed := vectorMagnitude(track.Velocity)
		flowGrid[cell] = append(flowGrid[cell], speed)
	}

	// Analyze grid cells for hotspots and bottlenecks
	for cell, count := range densityGrid {
		cellCenter := [3]float32{
			float32(cell[0])*gridSize + gridSize/2,
			float32(cell[1])*gridSize + gridSize/2,
			0,
		}

		// Calculate density (people per m²)
		cellArea := gridSize * gridSize
		density := float32(count) / cellArea

		if density > metrics.MaxDensity {
			metrics.MaxDensity = density
		}

		// Density hotspot detection
		if density > e.crowdAnalyzer.densityThreshold {
			metrics.DensityHotspots = append(metrics.DensityHotspots, Hotspot{
				Center:  cellCenter,
				Density: density,
				Count:   count,
			})
		}

		// Flow analysis
		if flows, ok := flowGrid[cell]; ok && len(flows) > 0 {
			avgFlow := average(flows)

			if avgFlow > metrics.MaxFlow {
				metrics.MaxFlow = avgFlow
			}

			// Bottleneck detection (high density + low flow)
			if density > e.crowdAnalyzer.densityThreshold && avgFlow < e.crowdAnalyzer.flowThreshold {
				metrics.FlowBottlenecks = append(metrics.FlowBottlenecks, Bottleneck{
					Center: cellCenter,
					Flow:   avgFlow,
					Count:  count,
				})
			}
		}
	}

	// Calculate global averages
	totalDensity := float32(0)
	totalFlow := float32(0)
	cellCount := len(densityGrid)

	for _, count := range densityGrid {
		cellArea := gridSize * gridSize
		totalDensity += float32(count) / cellArea
	}

	for _, flows := range flowGrid {
		totalFlow += average(flows)
	}

	if cellCount > 0 {
		metrics.AvgDensity = totalDensity / float32(cellCount)
		metrics.AvgFlow = totalFlow / float32(cellCount)
	}

	return metrics
}

// IsInCrowd determines if a position is within a crowd
func (m *CrowdMetrics) IsInCrowd(pos [3]float32, tracks map[string]*TrackState) bool {
	// Count nearby tracks within 3 meters
	nearbyCount := 0
	radius := float32(3.0)

	for _, track := range tracks {
		if !track.Active {
			continue
		}

		dist := distance3D(pos, track.Position)
		if dist < radius {
			nearbyCount++
		}
	}

	// In crowd if 3+ people within 3m (density > 0.1 people/m²)
	return nearbyCount >= 3
}

// LocalDensity calculates density around a position
func (m *CrowdMetrics) LocalDensity(pos [3]float32, tracks map[string]*TrackState) float32 {
	nearbyCount := 0
	radius := float32(3.0)

	for _, track := range tracks {
		if !track.Active {
			continue
		}

		dist := distance3D(pos, track.Position)
		if dist < radius {
			nearbyCount++
		}
	}

	area := 3.14159 * radius * radius
	return float32(nearbyCount) / area
}

// LocalFlow calculates average flow speed around a position
func (m *CrowdMetrics) LocalFlow(pos [3]float32, tracks map[string]*TrackState) float32 {
	speeds := make([]float32, 0)
	radius := float32(3.0)

	for _, track := range tracks {
		if !track.Active {
			continue
		}

		dist := distance3D(pos, track.Position)
		if dist < radius {
			speed := vectorMagnitude(track.Velocity)
			speeds = append(speeds, speed)
		}
	}

	if len(speeds) == 0 {
		return 0
	}

	return average(speeds)
}

// generateCrowdAlerts creates alerts for crowd-level anomalies
func (e *IntegratedAlertEngine) generateCrowdAlerts(
	metrics *CrowdMetrics,
	tracks map[string]*TrackState,
	ctx *Context,
) []*Alert {
	alerts := make([]*Alert, 0)

	// High density hotspots
	for _, hotspot := range metrics.DensityHotspots {
		if hotspot.Density > e.crowdAnalyzer.densityThreshold*1.5 {
			alert := &Alert{
				AlertID:     fmt.Sprintf("crowd_density_%d", time.Now().Unix()),
				AlertType:   "CROWD_DENSITY_HIGH",
				Severity:    "MEDIUM",
				Description: fmt.Sprintf("High crowd density: %.2f people/m² (%d people)", hotspot.Density, hotspot.Count),
				Timestamp:   time.Now(),
				TrackIDs:    []string{}, // Multiple tracks
				Metadata: map[string]interface{}{
					"density":     hotspot.Density,
					"people_count": hotspot.Count,
					"center_x":    hotspot.Center[0],
					"center_y":    hotspot.Center[1],
					"center_z":    hotspot.Center[2],
					"category":    "crowd",
				},
			}
			alerts = append(alerts, alert)
		}
	}

	// Flow bottlenecks
	for _, bottleneck := range metrics.FlowBottlenecks {
		alert := &Alert{
			AlertID:     fmt.Sprintf("bottleneck_%d", time.Now().Unix()),
			AlertType:   "FLOW_BOTTLENECK",
			Severity:    "LOW",
			Description: fmt.Sprintf("Crowd bottleneck: %.2f m/s flow (%d people)", bottleneck.Flow, bottleneck.Count),
			Timestamp:   time.Now(),
			TrackIDs:    []string{},
			Metadata: map[string]interface{}{
				"flow_speed":   bottleneck.Flow,
				"people_count": bottleneck.Count,
				"center_x":     bottleneck.Center[0],
				"center_y":     bottleneck.Center[1],
				"center_z":     bottleneck.Center[2],
				"category":     "crowd",
			},
		}
		alerts = append(alerts, alert)
	}

	return alerts
}

// updateThreatProfile updates threat tracking based on new alert
func (e *IntegratedAlertEngine) updateThreatProfile(
	trackID string,
	alert *Alert,
	track *TrackState,
	crowdMetrics *CrowdMetrics,
) {
	e.threatTracker.threatsMu.Lock()
	defer e.threatTracker.threatsMu.Unlock()

	profile, exists := e.threatTracker.activeThreats[trackID]
	if !exists {
		profile = &ThreatProfile{
			TrackID:       trackID,
			ThreatScore:   0,
			EventTypes:    make([]string, 0),
			FirstDetected: time.Now(),
			Position:      track.Position,
			Velocity:      track.Velocity,
		}
		e.threatTracker.activeThreats[trackID] = profile
	}

	// Update profile
	profile.LastUpdate = time.Now()
	profile.Position = track.Position
	profile.Velocity = track.Velocity

	// Add event type if not already present
	hasEvent := false
	for _, et := range profile.EventTypes {
		if et == alert.AlertType {
			hasEvent = true
			break
		}
	}
	if !hasEvent {
		profile.EventTypes = append(profile.EventTypes, alert.AlertType)
	}

	// Add threat score
	if score, ok := e.threatTracker.elevationRules[alert.AlertType]; ok {
		profile.ThreatScore += score
	}

	// Track crowd context
	inCrowd := crowdMetrics.IsInCrowd(track.Position, nil)
	profile.InCrowd = inCrowd
	if inCrowd {
		profile.CrowdEvents++
	} else {
		profile.IsolatedEvents++
	}

	// Determine severity
	if profile.ThreatScore >= 100 {
		profile.Severity = "CRITICAL"
	} else if profile.ThreatScore >= 50 {
		profile.Severity = "HIGH"
	} else if profile.ThreatScore >= 25 {
		profile.Severity = "MEDIUM"
	} else {
		profile.Severity = "LOW"
	}
}

// generateThreatElevationAlerts creates alerts for elevated threats
func (e *IntegratedAlertEngine) generateThreatElevationAlerts(
	tracks map[string]*TrackState,
) []*Alert {
	e.threatTracker.threatsMu.RLock()
	defer e.threatTracker.threatsMu.RUnlock()

	alerts := make([]*Alert, 0)

	for trackID, profile := range e.threatTracker.activeThreats {
		// Only elevate if score exceeds threshold
		if profile.ThreatScore < e.threatTracker.minThreatScore {
			continue
		}

		// Skip if recently alerted
		e.historyMu.RLock()
		if record, ok := e.alertHistory[trackID+"_THREAT_ELEVATED"]; ok {
			if time.Since(record.LastAlertTime) < e.debounceWindow {
				e.historyMu.RUnlock()
				continue
			}
		}
		e.historyMu.RUnlock()

		alert := &Alert{
			AlertID:   fmt.Sprintf("threat_elevated_%s_%d", trackID, time.Now().Unix()),
			AlertType: "THREAT_ELEVATED",
			Severity:  profile.Severity,
			Description: fmt.Sprintf(
				"Individual threat elevated: score=%d, events=%v, in_crowd=%v",
				profile.ThreatScore,
				profile.EventTypes,
				profile.InCrowd,
			),
			Timestamp: time.Now(),
			TrackIDs:  []string{trackID},
			Metadata: map[string]interface{}{
				"threat_score":     profile.ThreatScore,
				"event_types":      profile.EventTypes,
				"in_crowd":         profile.InCrowd,
				"isolated_events":  profile.IsolatedEvents,
				"crowd_events":     profile.CrowdEvents,
				"first_detected":   profile.FirstDetected,
				"duration_seconds": time.Since(profile.FirstDetected).Seconds(),
				"position_x":       profile.Position[0],
				"position_y":       profile.Position[1],
				"position_z":       profile.Position[2],
				"velocity_x":       profile.Velocity[0],
				"velocity_y":       profile.Velocity[1],
				"velocity_z":       profile.Velocity[2],
				"category":         "threat",
			},
		}

		alerts = append(alerts, alert)

		// Update alert history
		e.historyMu.Lock()
		e.alertHistory[trackID+"_THREAT_ELEVATED"] = &AlertRecord{
			LastAlertTime: time.Now(),
			AlertCount:    1,
			Severity:      profile.Severity,
		}
		e.historyMu.Unlock()
	}

	return alerts
}

// shouldEmitAlert applies debouncing logic
func (e *IntegratedAlertEngine) shouldEmitAlert(alert *Alert) bool {
	e.historyMu.RLock()
	defer e.historyMu.RUnlock()

	// Create unique key for this alert type + track
	key := alert.AlertType
	if len(alert.TrackIDs) > 0 {
		key += "_" + alert.TrackIDs[0]
	}

	record, exists := e.alertHistory[key]
	if !exists {
		// First time seeing this alert
		e.historyMu.RUnlock()
		e.historyMu.Lock()
		e.alertHistory[key] = &AlertRecord{
			LastAlertTime: time.Now(),
			AlertCount:    1,
			Severity:      alert.Severity,
		}
		e.historyMu.Unlock()
		e.historyMu.RLock()
		return true
	}

	// Check if enough time has passed
	if time.Since(record.LastAlertTime) < e.debounceWindow {
		return false // Debounced
	}

	// Update record
	e.historyMu.RUnlock()
	e.historyMu.Lock()
	record.LastAlertTime = time.Now()
	record.AlertCount++
	e.historyMu.Unlock()
	e.historyMu.RLock()

	return true
}

// CleanupInactiveTracks removes old threat profiles
func (e *IntegratedAlertEngine) CleanupInactiveTracks(timeout time.Duration) {
	e.threatTracker.threatsMu.Lock()
	defer e.threatTracker.threatsMu.Unlock()

	now := time.Now()
	for trackID, profile := range e.threatTracker.activeThreats {
		if now.Sub(profile.LastUpdate) > timeout {
			delete(e.threatTracker.activeThreats, trackID)
		}
	}
}

// GetActiveThreatCount returns number of active threats
func (e *IntegratedAlertEngine) GetActiveThreatCount() int {
	e.threatTracker.threatsMu.RLock()
	defer e.threatTracker.threatsMu.RUnlock()

	count := 0
	for _, profile := range e.threatTracker.activeThreats {
		if profile.ThreatScore >= e.threatTracker.minThreatScore {
			count++
		}
	}
	return count
}

// GetThreatProfiles returns all active threat profiles
func (e *IntegratedAlertEngine) GetThreatProfiles() []*ThreatProfile {
	e.threatTracker.threatsMu.RLock()
	defer e.threatTracker.threatsMu.RUnlock()

	profiles := make([]*ThreatProfile, 0, len(e.threatTracker.activeThreats))
	for _, profile := range e.threatTracker.activeThreats {
		if profile.ThreatScore >= e.threatTracker.minThreatScore {
			profiles = append(profiles, profile)
		}
	}
	return profiles
}

// Helper functions

func vectorMagnitude(v [3]float32) float32 {
	return float32(distance3D(v, [3]float32{0, 0, 0}))
}

func average(values []float32) float32 {
	if len(values) == 0 {
		return 0
	}
	sum := float32(0)
	for _, v := range values {
		sum += v
	}
	return sum / float32(len(values))
}
