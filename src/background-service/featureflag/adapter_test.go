package featureflag

import (
	"context"
	"errors"
	"maps"
	"net/http"
	"net/http/httptest"
	"strings"
	"sync/atomic"
	"testing"
	"time"

	dynatrace "github.com/Dynatrace/openfeature-provider-go"
	"github.com/open-feature/go-sdk/openfeature"
	"github.com/open-feature/go-sdk/openfeature/memprovider"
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

func TestGetBool_FlagNotInFeatureManagement_ReturnsDefaultWithoutError(t *testing.T) {
	server := newConfigServer(t, func() bool { return false })
	c := newTestConnector(t, server.URL, &atomic.Int32{})

	if err := c.run(context.Background()); err != nil {
		t.Fatalf("provider failed to start: %v", err)
	}

	a := NewAdapter(openfeature.NewClient(t.Name()))
	got, err := a.GetBool(context.Background(), "high_cpu_usage", false)
	if got != false || err != nil {
		t.Fatalf("expected (false, nil) for a flag the configuration doesn't define, got (%v, %v)", got, err)
	}
}

func TestGetBool_OtherEvaluationError_ReturnsError(t *testing.T) {
	// A string flag evaluated as a boolean fails with TYPE_MISMATCH, not FLAG_NOT_FOUND.
	provider := memprovider.NewInMemoryProvider(map[string]memprovider.InMemoryFlag{
		"factory_crisis": {State: memprovider.Enabled, DefaultVariant: "on", Variants: map[string]any{"on": "yes"}},
	})
	if err := openfeature.SetNamedProviderAndWait(t.Name(), provider); err != nil {
		t.Fatalf("provider failed to start: %v", err)
	}
	t.Cleanup(func() { openfeature.SetNamedProvider(t.Name(), openfeature.NoopProvider{}) })

	a := NewAdapter(openfeature.NewClient(t.Name()))
	if _, err := a.GetBool(context.Background(), "factory_crisis", false); err == nil {
		t.Fatal("expected the type mismatch to be returned as an error")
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

// startForTest runs Start with the given values and resets Domain's provider
// once the test is done, since OpenFeature's registry is process-wide.
func startForTest(t *testing.T, values config.Values) *Adapter {
	t.Helper()
	openfeature.SetNamedProviderAndWait(Domain, openfeature.NoopProvider{})
	t.Cleanup(func() { openfeature.SetNamedProviderAndWait(Domain, openfeature.NoopProvider{}) })
	Start(context.Background(), values)
	return NewAdapter(openfeature.NewClient(Domain))
}

func TestStart_NoSDKKeyEnvFlagTrue_FlagOn(t *testing.T) {
	for _, raw := range []string{"true", " TRUE "} {
		a := startForTest(t, config.Values{EnvSDKKey: "", "ENABLE_FACTORY_CRISIS": raw})

		if got, _ := a.GetBool(context.Background(), "factory_crisis", false); got != true {
			t.Fatalf("ENABLE_FACTORY_CRISIS=%q: expected true, got %v", raw, got)
		}
	}
}

// The expected flag -> variable mapping, written out by hand on purpose: a typo in
// EnvVariables must fail here rather than silently leave a pattern off.
var expectedEnvVariables = map[string]string{
	"db_not_responding":        "ENABLE_DB_NOT_RESPONDING",
	"ergo_aggregator_slowdown": "ENABLE_ERGO_AGGREGATOR_SLOWDOWN",
	"factory_crisis":           "ENABLE_FACTORY_CRISIS",
	"high_cpu_usage":           "ENABLE_HIGH_CPU_USAGE",
	"credit_card_meltdown":     "ENABLE_CREDIT_CARD_MELTDOWN",
	"credit_card_memory_leak":  "ENABLE_CREDIT_CARD_MEMORY_LEAK",
	"credit_card_validation":   "ENABLE_CREDIT_CARD_VALIDATION",
}

func TestEnvVariables_Always_MatchesExpectedMapping(t *testing.T) {
	if !maps.Equal(EnvVariables, expectedEnvVariables) {
		t.Fatalf("EnvVariables = %v, want %v", EnvVariables, expectedEnvVariables)
	}
}

func TestStart_NoSDKKeyOnlyOneEnvFlagTrue_OnlyThatFlagOn(t *testing.T) {
	for flag, variable := range expectedEnvVariables {
		t.Run(flag, func(t *testing.T) {
			a := startForTest(t, config.Values{EnvSDKKey: "", variable: "true"})

			for other := range expectedEnvVariables {
				want := other == flag
				// The default is the opposite of the expectation, so a flag
				// missing from the provider fails the comparison.
				if got, _ := a.GetBool(context.Background(), other, !want); got != want {
					t.Errorf("%s=true: flag %s = %v, want %v", variable, other, got, want)
				}
			}
		})
	}
}

func TestStart_NoSDKKeyEnvFlagUnset_FlagOff(t *testing.T) {
	a := startForTest(t, config.Values{EnvSDKKey: "   "})

	if got, _ := a.GetBool(context.Background(), "factory_crisis", true); got != false {
		t.Fatalf("expected false, got %v", got)
	}
}

func TestStart_NoSDKKeyEnvFlagInvalid_FlagOff(t *testing.T) {
	a := startForTest(t, config.Values{"ENABLE_FACTORY_CRISIS": "yes"})

	if got, _ := a.GetBool(context.Background(), "factory_crisis", true); got != false {
		t.Fatalf("expected false, got %v", got)
	}
}

func TestStart_MalformedSDKKeyEnvFlagTrue_IgnoresEnvFlag(t *testing.T) {
	// A malformed key fails provider construction, so nothing is ever registered:
	// the result doesn't depend on when the background goroutine runs.
	startForTest(t, config.Values{EnvSDKKey: "not-a-valid-key", "ENABLE_FACTORY_CRISIS": "true"})

	if got := openfeature.NamedProviderMetadata(Domain).Name; got != "NoopProvider" {
		t.Fatalf("expected ENABLE_* to be ignored when an SDK key is set, got provider %q", got)
	}
}

func TestEnvVariables_AllInConfigRegistry_Registered(t *testing.T) {
	registered := map[string]bool{}
	for _, spec := range config.Registry {
		registered[spec.Name] = true
	}
	for key, variable := range EnvVariables {
		if !registered[variable] {
			t.Errorf("%s (flag %s) is missing from config.Registry, so CheckEnv never reads it", variable, key)
		}
	}
}
