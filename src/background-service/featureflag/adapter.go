package featureflag

import (
	"context"

	"github.com/open-feature/go-sdk/openfeature"
)

type Adapter struct {
	client *openfeature.Client
}

type FlagService interface {
	GetBool(ctx context.Context, id string, defaultVal bool) (bool, error)
}

func NewAdapter(client *openfeature.Client) *Adapter {
	return &Adapter{client: client}
}

// GetBool returns the flag's value. A flag that isn't defined in Feature Management
// (never created, deleted or archived) is off: it returns defaultVal with no error, as
// the other services do. Every other evaluation error, such as a provider that isn't
// ready yet, is returned with defaultVal so the caller can keep its current state.
func (a *Adapter) GetBool(ctx context.Context, id string, defaultVal bool) (bool, error) {
	details, err := a.client.BooleanValueDetails(ctx, id, defaultVal, openfeature.NewEvaluationContext("", nil))
	if err != nil {
		if details.ErrorCode == openfeature.FlagNotFoundCode {
			return defaultVal, nil
		}
		return details.Value, err
	}
	return details.Value, nil
}
