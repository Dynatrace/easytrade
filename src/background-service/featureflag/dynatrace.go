package featureflag

import (
	"context"
	"strings"
	"time"

	dynatrace "github.com/Dynatrace/openfeature-provider-go"
	"github.com/open-feature/go-sdk/openfeature"
	"go.uber.org/zap"

	"dynatrace.com/easytrade/background-service/config"
	"dynatrace.com/easytrade/background-service/logger"
)

// Domain is the OpenFeature domain the Dynatrace provider is registered under.
// Clients created with openfeature.NewClient(Domain) evaluate against it.
const Domain = "background-service"

const (
	EnvSDKKey        = "DT_FM_SDK_KEY"
	EnvConfigOrigin  = "DT_FM_CONFIG_ORIGIN"
	EnvMetricsOrigin = "DT_FM_METRICS_ORIGIN"

	retryMinDelay = 5 * time.Second
	retryMaxDelay = 60 * time.Second
)

// Start chooses where flag values come from and returns immediately:
//   - SDK key set: registers the Dynatrace Feature Management provider in the
//     background (ENABLE_* variables are ignored). Until it is ready, every flag
//     evaluates to its code default (all problem patterns off).
//   - No SDK key: registers static values from the ENABLE_* variables, read once.
func Start(ctx context.Context, values config.Values) {
	log := logger.GetSugar().Named("featureflag")
	envFlags := readEnvFlags(values, log)
	enabled := enabledVariables(envFlags)

	sdkKey := strings.TrimSpace(values.Get(EnvSDKKey))
	if sdkKey == "" {
		if enabled == "" {
			enabled = "none"
		}
		log.Infof("%s not set; feature flags come from ENABLE_* environment variables (enabled: %s)", EnvSDKKey, enabled)
		// An in-memory provider is ready as soon as it is registered.
		if err := openfeature.SetNamedProviderAndWait(Domain, newEnvProvider(envFlags)); err != nil {
			log.Errorw("Feature flag provider not started; flags use their code defaults", "err", err)
		}
		return
	}
	if enabled != "" {
		log.Warnf("%s is set, so Dynatrace Feature Management controls the flags and %s is ignored", EnvSDKKey, enabled)
	}

	var opts []dynatrace.ProviderOption
	if origin := values.Get(EnvConfigOrigin); origin != "" {
		opts = append(opts, dynatrace.WithConfigOrigin(origin))
	}
	if origin := values.Get(EnvMetricsOrigin); origin != "" {
		opts = append(opts, dynatrace.WithMetricsOrigin(origin))
	}

	c := connector{
		domain: Domain,
		newProvider: func() (openfeature.FeatureProvider, error) {
			return dynatrace.NewProvider(sdkKey, opts...)
		},
		minDelay: retryMinDelay,
		maxDelay: retryMaxDelay,
		log:      log,
	}
	go func() {
		if err := c.run(ctx); err != nil && ctx.Err() == nil {
			log.Errorw("Feature flag provider not started; flags use their code defaults", "err", err)
		}
	}()
}

// connector registers a provider and keeps retrying with a fresh one until
// initialization succeeds.
//
// Workaround: openfeature-provider-go v0.1.1-alpha stops for good when its
// first CDN fetch fails, because Init returns before background polling
// starts. Remove this retry loop once the provider keeps syncing after a
// failed first fetch (expected with SSE support in the Go provider).
type connector struct {
	domain      string
	newProvider func() (openfeature.FeatureProvider, error)
	minDelay    time.Duration
	maxDelay    time.Duration
	log         *zap.SugaredLogger
}

// run blocks until a provider initializes successfully, ctx is cancelled, or
// the provider cannot be constructed (e.g. a malformed SDK key, which retrying
// would not fix).
func (c connector) run(ctx context.Context) error {
	delay := c.minDelay
	for attempt := 1; ; attempt++ {
		provider, err := c.newProvider()
		if err != nil {
			return err
		}
		err = openfeature.SetNamedProviderAndWait(c.domain, provider)
		if err == nil {
			c.log.Infow("Feature flag provider ready", "attempt", attempt)
			return nil
		}
		c.log.Warnw("Feature flag provider failed to initialize; flags use their code defaults until it succeeds",
			"attempt", attempt, "retryIn", delay, "err", err)

		select {
		case <-ctx.Done():
			return ctx.Err()
		case <-time.After(delay):
		}
		delay = min(delay*2, c.maxDelay)
	}
}
