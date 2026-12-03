package featureflag

import (
	"maps"
	"slices"
	"strings"

	"github.com/open-feature/go-sdk/openfeature/memprovider"
	"go.uber.org/zap"

	"dynatrace.com/easytrade/background-service/config"
)

// EnvVariables maps each problem-pattern flag key to the ENABLE_* environment
// variable that sets it when no SDK key is configured. Every flag-reading service
// reads all seven, so a deployment can set them once for all services.
// Each variable must also be listed in config.Registry.
var EnvVariables = map[string]string{
	"db_not_responding":        "ENABLE_DB_NOT_RESPONDING",
	"ergo_aggregator_slowdown": "ENABLE_ERGO_AGGREGATOR_SLOWDOWN",
	"factory_crisis":           "ENABLE_FACTORY_CRISIS",
	"high_cpu_usage":           "ENABLE_HIGH_CPU_USAGE",
	"credit_card_meltdown":     "ENABLE_CREDIT_CARD_MELTDOWN",
	"credit_card_memory_leak":  "ENABLE_CREDIT_CARD_MEMORY_LEAK",
	"credit_card_validation":   "ENABLE_CREDIT_CARD_VALIDATION",
}

// readEnvFlags reads every flag's ENABLE_* value. Unset counts as false; anything
// other than "true" or "false" (case-insensitive) is logged and counts as false.
func readEnvFlags(values config.Values, log *zap.SugaredLogger) map[string]bool {
	flags := make(map[string]bool, len(EnvVariables))
	for key, variable := range EnvVariables {
		raw := strings.TrimSpace(values.Get(variable))
		switch {
		case raw == "" || strings.EqualFold(raw, "false"):
			flags[key] = false
		case strings.EqualFold(raw, "true"):
			flags[key] = true
		default:
			log.Warnf("%s=%s is not true or false; flag %s is off", variable, raw, key)
			flags[key] = false
		}
	}
	return flags
}

// newEnvProvider returns an in-memory provider serving the given static flag values.
func newEnvProvider(flags map[string]bool) *memprovider.InMemoryProvider {
	inMemory := make(map[string]memprovider.InMemoryFlag, len(flags))
	for key, enabled := range flags {
		variant := "off"
		if enabled {
			variant = "on"
		}
		inMemory[key] = memprovider.InMemoryFlag{
			State:          memprovider.Enabled,
			DefaultVariant: variant,
			Variants:       map[string]any{"on": true, "off": false},
		}
	}
	return memprovider.NewInMemoryProvider(inMemory)
}

// enabledVariables lists the ENABLE_* variables set to true, for log messages.
func enabledVariables(flags map[string]bool) string {
	var enabled []string
	for _, key := range slices.Sorted(maps.Keys(flags)) {
		if flags[key] {
			enabled = append(enabled, EnvVariables[key])
		}
	}
	return strings.Join(enabled, ", ")
}
