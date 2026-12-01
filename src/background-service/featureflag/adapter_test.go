package featureflag

import (
	"context"
	"errors"
	"net/http"
	"net/http/httptest"
	"strings"
	"sync/atomic"
	"testing"
	"time"

	dynatrace "github.com/Dynatrace/openfeature-provider-go"
	"github.com/open-feature/go-sdk/openfeature"
	"go.uber.org/zap"

	"dynatrace.com/easytrade/background-service/config"
)

// Well-formed but fake SDK key; the config origin is overridden to a local test server.
const testSDKKey = "dt01.server_us_abcdefghij12.0123456789abcdef0123456789abcdef_abcdef1234"

const factoryCrisisOn = `{"flags":{"factory_crisis":{"state":"ENABLED","variants":{"on":true,"off":false},"defaultVariant":"on"}}}`

// newConfigServer serves the flag configuration, or 503 while unavailable() is true.
// Metrics posts are accepted and ignored.
func newConfigServer(t *testing.T, unavailable func() bool) *httptest.Server {
	t.Helper()
	server := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		if !strings.HasPrefix(r.URL.Path, "/server/") {
			w.WriteHeader(http.StatusAccepted)
			return
		}
		if unavailable() {
			w.WriteHeader(http.StatusServiceUnavailable)
			return
		}
		w.Header().Set("ETag", "v1")
		w.Write([]byte(factoryCrisisOn))
	}))
	t.Cleanup(server.Close)
	return server
}

// newTestConnector returns a connector registering providers under a domain
// unique to the running test. created counts the providers it constructs.
func newTestConnector(t *testing.T, origin string, created *atomic.Int32) connector {
	t.Helper()
	c := connector{
		domain: t.Name(),
		newProvider: func() (openfeature.FeatureProvider, error) {
			created.Add(1)
			return dynatrace.NewProvider(testSDKKey,
				dynatrace.WithConfigOrigin(origin), dynatrace.WithMetricsOrigin(origin))
		},
		minDelay: time.Millisecond,
		maxDelay: time.Millisecond,
		log:      zap.NewNop().Sugar(),
	}
	// Shut down the provider (and its polling) once the test is done.
	t.Cleanup(func() { openfeature.SetNamedProvider(t.Name(), openfeature.NoopProvider{}) })
	return c
}

func TestGetBool_ConfigAvailable_ReturnsFlagValue(t *testing.T) {
	server := newConfigServer(t, func() bool { return false })
	c := newTestConnector(t, server.URL, &atomic.Int32{})

	if err := c.run(context.Background()); err != nil {
		t.Fatalf("provider failed to start: %v", err)
	}

	a := NewAdapter(openfeature.NewClient(t.Name()))
	if got, _ := a.GetBool(context.Background(), "factory_crisis", false); got != true {
		t.Fatalf("expected true, got %v", got)
	}
}

func TestRun_FirstInitFails_RetriesWithNewProviderUntilReady(t *testing.T) {
	created := &atomic.Int32{}
	// Unavailable for every fetch made by the first provider, available once a second one is created.
	server := newConfigServer(t, func() bool { return created.Load() < 2 })
	c := newTestConnector(t, server.URL, created)

	if err := c.run(context.Background()); err != nil {
		t.Fatalf("provider failed to start: %v", err)
	}

	a := NewAdapter(openfeature.NewClient(t.Name()))
	if got, _ := a.GetBool(context.Background(), "factory_crisis", false); got != true {
		t.Fatalf("expected true after recovery, got %v", got)
	}
}

func TestRun_ContextCancelled_StopsRetrying(t *testing.T) {
	server := newConfigServer(t, func() bool { return true })
	created := &atomic.Int32{}
	c := newTestConnector(t, server.URL, created)
	ctx, cancel := context.WithCancel(context.Background())
	newProvider := c.newProvider
	c.newProvider = func() (openfeature.FeatureProvider, error) {
		cancel() // cancel during the first attempt
		return newProvider()
	}

	if err := c.run(ctx); !errors.Is(err, context.Canceled) {
		t.Fatalf("expected context.Canceled, got %v", err)
	}
	if got := created.Load(); got != 1 {
		t.Fatalf("expected exactly 1 provider attempt, got %d", got)
	}
}

func TestRun_MalformedSDKKey_ReturnsErrorWithoutRetrying(t *testing.T) {
	c := newTestConnector(t, "http://127.0.0.1", &atomic.Int32{})
	c.newProvider = func() (openfeature.FeatureProvider, error) {
		return dynatrace.NewProvider("not-a-valid-key")
	}

	if err := c.run(context.Background()); err == nil {
		t.Fatal("expected an error for a malformed SDK key")
	}
}

func TestStart_NoSDKKey_RegistersNoProvider(t *testing.T) {
	for _, key := range []string{"", "   "} {
		Start(context.Background(), config.Values{EnvSDKKey: key})

		if got := openfeature.NamedProviderMetadata(Domain).Name; got != "NoopProvider" {
			t.Fatalf("SDK key %q: expected no provider for domain %q, got %q", key, Domain, got)
		}
	}
}
