package main

import (
	"encoding/json"
	"testing"

	sentinelpb "github.com/sentinel/contracts/gen/go"

	"google.golang.org/protobuf/proto"
)

func TestEncodePayloadDetection(t *testing.T) {
	det := &sentinelpb.Detection{
		Key: &sentinelpb.FrameKey{
			SiteId: "site-test",
			CamId:  "cam01",
			TsMs:   1234567890,
			Seq:    42,
		},
		DetectionId: "det-1",
		Cls:         "person",
		Conf:        0.92,
		X:           100,
		Y:           120,
		W:           200,
		H:           250,
	}

	data, err := proto.Marshal(det)
	if err != nil {
		t.Fatalf("failed to marshal detection: %v", err)
	}

	payload, err := encodePayload(detectionSubjectPrefix+"site-test.cam01", data)
	if err != nil {
		t.Fatalf("encodePayload returned error: %v", err)
	}

	var decoded map[string]any
	if err := json.Unmarshal(payload, &decoded); err != nil {
		t.Fatalf("failed to JSON decode payload: %v", err)
	}

	if got := decoded["cls"]; got != det.Cls {
		t.Fatalf("expected cls %q, got %v", det.Cls, got)
	}

	if got := decoded["detectionId"]; got != det.DetectionId {
		t.Fatalf("expected detectionId %q, got %v", det.DetectionId, got)
	}
}
