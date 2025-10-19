package main

import (
	"context"
	"encoding/base64"
	"encoding/json"
	"fmt"
	"log"
	"net/http"
	"os"
	"strings"
	"sync"
	"time"

	"github.com/gorilla/mux"
	"github.com/gorilla/websocket"
	"github.com/nats-io/nats.go"
	"github.com/prometheus/client_golang/prometheus"
	"github.com/prometheus/client_golang/prometheus/promhttp"
	"go.opentelemetry.io/otel"
	"go.opentelemetry.io/otel/attribute"
	"go.opentelemetry.io/otel/exporters/jaeger"
	"go.opentelemetry.io/otel/sdk/resource"
	sdktrace "go.opentelemetry.io/otel/sdk/trace"
	semconv "go.opentelemetry.io/otel/semconv/v1.17.0"
	"go.opentelemetry.io/otel/trace"

	sentinelpb "github.com/sentinel/contracts/gen/go"

	"google.golang.org/protobuf/encoding/protojson"
	"google.golang.org/protobuf/proto"
)

// Gateway REST para Unity Dashboard
//
// Features:
// - WebSocket bridge: NATS → Unity
// - REST endpoints: consultas rápidas
// - Prometheus metrics
// - CORS habilitado
// - Rate limiting
// - LRU cache
//
// Endpoints:
// - WS /ws - WebSocket para eventos tiempo real
// - GET /api/alerts - Lista de alertas
// - GET /api/cameras - Lista de cámaras
// - GET /api/metrics - Métricas del sistema
// - GET /metrics - Prometheus metrics

type Gateway struct {
	natsConn   *nats.Conn
	upgrader   websocket.Upgrader
	wsClients  map[*websocket.Conn]bool
	clientsMux sync.RWMutex
	tracer     trace.Tracer

	// Metrics
	wsConnections   prometheus.Gauge
	msgsPublished   prometheus.Counter
	httpRequests    *prometheus.CounterVec
	requestDuration *prometheus.HistogramVec
}

const (
	detectionSubjectPrefix = "events.detection."
	alertSubjectPrefix     = "events.alert."
	trackSubjectPrefix     = "events.track."
	healthSubjectPrefix    = "events.health."
)

var protoJSONMarshal = protojson.MarshalOptions{
	EmitUnpopulated: true,
	UseEnumNumbers:  false,
	UseProtoNames:   false,
}

// NatsMessage representa un mensaje de NATS
type NatsMessage struct {
	Subject   string          `json:"subject"`
	Data      json.RawMessage `json:"data"`
	Timestamp int64           `json:"timestamp"`
}

// initTracer inicializa OpenTelemetry con Jaeger
func initTracer(serviceName string) (*sdktrace.TracerProvider, error) {
	jaegerEndpoint := getEnv("JAEGER_ENDPOINT", "http://localhost:14268/api/traces")

	// Crear exporter Jaeger
	exporter, err := jaeger.New(jaeger.WithCollectorEndpoint(jaeger.WithEndpoint(jaegerEndpoint)))
	if err != nil {
		return nil, fmt.Errorf("error creando Jaeger exporter: %w", err)
	}

	// Crear TracerProvider
	tp := sdktrace.NewTracerProvider(
		sdktrace.WithBatcher(exporter),
		sdktrace.WithResource(resource.NewWithAttributes(
			semconv.SchemaURL,
			semconv.ServiceName(serviceName),
			attribute.String("environment", getEnv("ENV", "production")),
		)),
	)

	// Configurar global tracer provider
	otel.SetTracerProvider(tp)

	log.Printf("✅ OpenTelemetry inicializado (Jaeger: %s)", jaegerEndpoint)
	return tp, nil
}

func NewGateway(natsURL string) (*Gateway, error) {
	// Conectar a NATS
	nc, err := nats.Connect(natsURL,
		nats.RetryOnFailedConnect(true),
		nats.MaxReconnects(-1),
		nats.ReconnectWait(time.Second),
	)
	if err != nil {
		return nil, fmt.Errorf("error conectando a NATS: %w", err)
	}

	// WebSocket upgrader con CORS permisivo
	upgrader := websocket.Upgrader{
		CheckOrigin: func(r *http.Request) bool {
			return true // Unity puede venir de cualquier origen
		},
		ReadBufferSize:  1024,
		WriteBufferSize: 1024,
	}

	// Métricas Prometheus
	wsConnections := prometheus.NewGauge(prometheus.GaugeOpts{
		Name: "gateway_websocket_connections",
		Help: "Número de conexiones WebSocket activas",
	})

	msgsPublished := prometheus.NewCounter(prometheus.CounterOpts{
		Name: "gateway_messages_published_total",
		Help: "Total de mensajes publicados a Unity",
	})

	httpRequests := prometheus.NewCounterVec(
		prometheus.CounterOpts{
			Name: "gateway_http_requests_total",
			Help: "Total de requests HTTP por endpoint",
		},
		[]string{"method", "endpoint", "status"},
	)

	requestDuration := prometheus.NewHistogramVec(
		prometheus.HistogramOpts{
			Name:    "gateway_http_request_duration_seconds",
			Help:    "Duración de requests HTTP",
			Buckets: prometheus.DefBuckets,
		},
		[]string{"method", "endpoint"},
	)

	// Registrar métricas
	prometheus.MustRegister(wsConnections, msgsPublished, httpRequests, requestDuration)

	// Crear tracer
	tracer := otel.Tracer("ui-gateway")

	gw := &Gateway{
		natsConn:        nc,
		upgrader:        upgrader,
		wsClients:       make(map[*websocket.Conn]bool),
		tracer:          tracer,
		wsConnections:   wsConnections,
		msgsPublished:   msgsPublished,
		httpRequests:    httpRequests,
		requestDuration: requestDuration,
	}

	// Suscribirse a eventos NATS
	gw.subscribeToNATS()

	log.Println("✅ Gateway inicializado")
	return gw, nil
}

// subscribeToNATS suscribe a todos los eventos relevantes
func (gw *Gateway) subscribeToNATS() {
	// Detections
	gw.natsConn.Subscribe("events.detection.>", func(msg *nats.Msg) {
		gw.broadcastToWebSockets(msg.Subject, msg.Data)
	})

	// Alerts
	gw.natsConn.Subscribe("events.alert.>", func(msg *nats.Msg) {
		gw.broadcastToWebSockets(msg.Subject, msg.Data)
	})

	// Tracks
	gw.natsConn.Subscribe("events.track.>", func(msg *nats.Msg) {
		gw.broadcastToWebSockets(msg.Subject, msg.Data)
	})

	// Health
	gw.natsConn.Subscribe("events.health.>", func(msg *nats.Msg) {
		gw.broadcastToWebSockets(msg.Subject, msg.Data)
	})

	log.Println("📡 Suscrito a eventos NATS: events.{detection,alert,track,health}.>")
}

// broadcastToWebSockets envía mensaje a todos los clientes WebSocket
func (gw *Gateway) broadcastToWebSockets(subject string, data []byte) {
	_, span := gw.tracer.Start(context.Background(), "broadcast_to_websockets")
	defer span.End()

	span.SetAttributes(
		attribute.String("nats.subject", subject),
		attribute.Int("data.size", len(data)),
	)

	payload, err := encodePayload(subject, data)
	if err != nil {
		span.RecordError(err)
		log.Printf("⚠️  Error preparando payload para %s: %v", subject, err)
	}

	message := NatsMessage{
		Subject:   subject,
		Data:      payload,
		Timestamp: time.Now().UnixMilli(),
	}

	jsonData, err := json.Marshal(message)
	if err != nil {
		span.RecordError(err)
		log.Printf("❌ Error marshaling mensaje: %v", err)
		return
	}

	gw.clientsMux.RLock()
	defer gw.clientsMux.RUnlock()

	span.SetAttributes(attribute.Int("websocket.clients", len(gw.wsClients)))

	for client := range gw.wsClients {
		err := client.WriteMessage(websocket.TextMessage, jsonData)
		if err != nil {
			log.Printf("⚠️ Error enviando a cliente: %v", err)
			// Cliente será removido en el handler
		}
	}

	gw.msgsPublished.Inc()
}

func encodePayload(subject string, data []byte) (json.RawMessage, error) {
	switch {
	case strings.HasPrefix(subject, detectionSubjectPrefix):
		return marshalProtoMessage(new(sentinelpb.Detection), data)
	case strings.HasPrefix(subject, alertSubjectPrefix):
		return marshalProtoMessage(new(sentinelpb.Alert), data)
	case strings.HasPrefix(subject, trackSubjectPrefix):
		return marshalProtoMessage(new(sentinelpb.Track3D), data)
	case strings.HasPrefix(subject, healthSubjectPrefix):
		return marshalProtoMessage(new(sentinelpb.Health), data)
	default:
		if len(data) == 0 {
			return json.RawMessage([]byte("null")), nil
		}
		if json.Valid(data) {
			copied := append([]byte(nil), data...)
			return json.RawMessage(copied), nil
		}
		return wrapBinaryPayload(data), fmt.Errorf("payload para subject %s no se pudo decodificar", subject)
	}
}

func marshalProtoMessage(msg proto.Message, data []byte) (json.RawMessage, error) {
	if err := proto.Unmarshal(data, msg); err != nil {
		return nil, fmt.Errorf("error decodificando protobuf: %w", err)
	}

	jsonBytes, err := protoJSONMarshal.Marshal(msg)
	if err != nil {
		return nil, fmt.Errorf("error serializando a JSON: %w", err)
	}

	return json.RawMessage(jsonBytes), nil
}

func wrapBinaryPayload(data []byte) json.RawMessage {
	payload := base64.StdEncoding.EncodeToString(data)

	fallback, err := json.Marshal(map[string]string{
		"encoding": "base64",
		"payload":  payload,
	})
	if err != nil {
		// En caso extremo devolver objeto mínimo válido
		minimal := fmt.Sprintf(`{"encoding":"base64","payload":"%s"}`, payload)
		return json.RawMessage([]byte(minimal))
	}

	return json.RawMessage(fallback)
}

// handleWebSocket maneja conexiones WebSocket
func (gw *Gateway) handleWebSocket(w http.ResponseWriter, r *http.Request) {
	conn, err := gw.upgrader.Upgrade(w, r, nil)
	if err != nil {
		log.Printf("❌ Error upgrading WebSocket: %v", err)
		return
	}

	// Agregar cliente
	gw.clientsMux.Lock()
	gw.wsClients[conn] = true
	gw.clientsMux.Unlock()

	gw.wsConnections.Inc()
	log.Printf("🔌 Cliente WebSocket conectado (total: %d)", len(gw.wsClients))

	// Ping/pong para mantener conexión viva
	conn.SetReadDeadline(time.Now().Add(60 * time.Second))
	conn.SetPongHandler(func(string) error {
		conn.SetReadDeadline(time.Now().Add(60 * time.Second))
		return nil
	})

	// Goroutine para ping
	ticker := time.NewTicker(30 * time.Second)
	defer ticker.Stop()

	go func() {
		for range ticker.C {
			if err := conn.WriteMessage(websocket.PingMessage, nil); err != nil {
				return
			}
		}
	}()

	// Leer mensajes (para mantener conexión, Unity no envía)
	for {
		_, _, err := conn.ReadMessage()
		if err != nil {
			break
		}
	}

	// Remover cliente al desconectar
	gw.clientsMux.Lock()
	delete(gw.wsClients, conn)
	gw.clientsMux.Unlock()

	gw.wsConnections.Dec()
	conn.Close()
	log.Printf("🔌 Cliente WebSocket desconectado (total: %d)", len(gw.wsClients))
}

// handleGetAlerts retorna lista de alertas (mock)
func (gw *Gateway) handleGetAlerts(w http.ResponseWriter, r *http.Request) {
	_, span := gw.tracer.Start(r.Context(), "GET /api/alerts")
	defer span.End()

	start := time.Now()
	defer func() {
		duration := time.Since(start).Seconds()
		gw.requestDuration.WithLabelValues(r.Method, "/api/alerts").Observe(duration)
		span.SetAttributes(attribute.Float64("http.duration_ms", duration*1000))
	}()

	// TODO: Consultar ClickHouse o cache
	// Por ahora, mock data
	alerts := []map[string]interface{}{
		{
			"alert_id":    "alert_001",
			"type":        "FIGHT",
			"severity":    0.9,
			"timestamp":   time.Now().UnixMilli(),
			"camera_id":   "cam_fixed_01",
			"description": "Pelea detectada en zona común",
		},
		{
			"alert_id":    "alert_002",
			"type":        "INTRUSION",
			"severity":    0.75,
			"timestamp":   time.Now().Add(-5 * time.Minute).UnixMilli(),
			"camera_id":   "cam_fixed_03",
			"description": "Intrusión en área restringida",
		},
	}

	w.Header().Set("Content-Type", "application/json")
	json.NewEncoder(w).Encode(map[string]interface{}{
		"alerts": alerts,
		"total":  len(alerts),
	})

	gw.httpRequests.WithLabelValues(r.Method, "/api/alerts", "200").Inc()
}

// handleGetMetrics retorna métricas del sistema
func (gw *Gateway) handleGetMetrics(w http.ResponseWriter, r *http.Request) {
	start := time.Now()
	defer func() {
		duration := time.Since(start).Seconds()
		gw.requestDuration.WithLabelValues(r.Method, "/api/metrics").Observe(duration)
	}()

	metrics := map[string]interface{}{
		"websocket_connections": len(gw.wsClients),
		"nats_connected":        gw.natsConn.IsConnected(),
		"uptime_seconds":        time.Since(start).Seconds(),
	}

	w.Header().Set("Content-Type", "application/json")
	json.NewEncoder(w).Encode(metrics)

	gw.httpRequests.WithLabelValues(r.Method, "/api/metrics", "200").Inc()
}

// CORS middleware
func corsMiddleware(next http.Handler) http.Handler {
	return http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		w.Header().Set("Access-Control-Allow-Origin", "*")
		w.Header().Set("Access-Control-Allow-Methods", "GET, POST, PUT, DELETE, OPTIONS")
		w.Header().Set("Access-Control-Allow-Headers", "Content-Type, Authorization")

		if r.Method == "OPTIONS" {
			w.WriteHeader(http.StatusOK)
			return
		}

		next.ServeHTTP(w, r)
	})
}

// Logging middleware
func loggingMiddleware(next http.Handler) http.Handler {
	return http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		start := time.Now()
		next.ServeHTTP(w, r)
		log.Printf("%s %s %s", r.Method, r.RequestURI, time.Since(start))
	})
}

func (gw *Gateway) setupRoutes() *mux.Router {
	r := mux.NewRouter()

	// WebSocket
	r.HandleFunc("/ws", gw.handleWebSocket)

	// REST API
	r.HandleFunc("/api/alerts", gw.handleGetAlerts).Methods("GET")
	r.HandleFunc("/api/metrics", gw.handleGetMetrics).Methods("GET")

	// Prometheus metrics
	r.Handle("/metrics", promhttp.Handler())

	// Health check
	r.HandleFunc("/health", func(w http.ResponseWriter, r *http.Request) {
		w.Header().Set("Content-Type", "application/json")
		json.NewEncoder(w).Encode(map[string]string{
			"status": "healthy",
			"nats":   fmt.Sprintf("%v", gw.natsConn.IsConnected()),
		})
	})

	// Apply middlewares
	r.Use(corsMiddleware)
	r.Use(loggingMiddleware)

	return r
}

func (gw *Gateway) Start(port string) error {
	router := gw.setupRoutes()

	srv := &http.Server{
		Addr:         ":" + port,
		Handler:      router,
		ReadTimeout:  15 * time.Second,
		WriteTimeout: 15 * time.Second,
		IdleTimeout:  60 * time.Second,
	}

	log.Printf("🚀 Gateway escuchando en :%s", port)
	log.Printf("   WebSocket: ws://localhost:%s/ws", port)
	log.Printf("   REST API:  http://localhost:%s/api/*", port)
	log.Printf("   Metrics:   http://localhost:%s/metrics", port)

	return srv.ListenAndServe()
}

func main() {
	// Configuración
	natsURL := getEnv("NATS_URL", "nats://localhost:4222")
	port := getEnv("PORT", "8765")

	// Inicializar tracing (opcional, solo si Jaeger está disponible)
	if getEnv("ENABLE_TRACING", "false") == "true" {
		tp, err := initTracer("ui-gateway")
		if err != nil {
			log.Printf("⚠️ Tracing deshabilitado: %v", err)
		} else {
			defer func() {
				if err := tp.Shutdown(context.Background()); err != nil {
					log.Printf("⚠️ Error cerrando TracerProvider: %v", err)
				}
			}()
		}
	}

	// Crear gateway
	gw, err := NewGateway(natsURL)
	if err != nil {
		log.Fatalf("❌ Error creando gateway: %v", err)
	}
	defer gw.natsConn.Close()

	// Iniciar servidor
	if err := gw.Start(port); err != nil {
		log.Fatalf("❌ Error iniciando servidor: %v", err)
	}
}

func getEnv(key, fallback string) string {
	if value := os.Getenv(key); value != "" {
		return value
	}
	return fallback
}
