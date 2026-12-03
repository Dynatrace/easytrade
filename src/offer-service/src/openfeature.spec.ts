import { strict as assert } from "node:assert"
import { test } from "node:test"
import { DynatraceProvider } from "@dynatrace/openfeature-provider-node"
import {
    OpenFeature,
    Provider,
    TypedInMemoryProvider,
} from "@openfeature/server-sdk"
import { SDK_KEY_ENV, createFeatureManagementProvider } from "./openfeature"

// Well-formed but fake SDK key; nothing is fetched in these tests.
const FAKE_SDK_KEY =
    "dt01.server_us_abcdefghij12.0123456789abcdef0123456789abcdef_abcdef1234"

const SLOWDOWN_FLAG = "ergo_aggregator_slowdown"
const SLOWDOWN_VAR = "ENABLE_ERGO_AGGREGATOR_SLOWDOWN"

// Evaluates the slowdown flag through OpenFeature, under a domain unique to the test.
async function evaluate(
    domain: string,
    provider: Provider | undefined,
    defaultValue: boolean
): Promise<boolean> {
    assert.ok(provider !== undefined, "expected a provider")
    await OpenFeature.setProviderAndWait(domain, provider)
    return OpenFeature.getClient(domain).getBooleanValue(
        SLOWDOWN_FLAG,
        defaultValue
    )
}

test("createFeatureManagementProvider_noSdkKey_returnsEnvironmentProvider", () => {
    assert.ok(
        createFeatureManagementProvider({}) instanceof TypedInMemoryProvider
    )
})

test("createFeatureManagementProvider_blankSdkKey_returnsEnvironmentProvider", () => {
    const provider = createFeatureManagementProvider({ [SDK_KEY_ENV]: " " })
    assert.ok(provider instanceof TypedInMemoryProvider)
})

test("createFeatureManagementProvider_noSdkKeyEnvFlagTrue_flagOn", async (t) => {
    const provider = createFeatureManagementProvider({ [SLOWDOWN_VAR]: "true" })
    assert.equal(await evaluate(t.name, provider, false), true)
})

test("createFeatureManagementProvider_noSdkKeyEnvFlagUppercase_flagOn", async (t) => {
    const provider = createFeatureManagementProvider({
        [SLOWDOWN_VAR]: " TRUE ",
    })
    assert.equal(await evaluate(t.name, provider, false), true)
})

test("createFeatureManagementProvider_noSdkKeyEnvFlagUnset_flagOff", async (t) => {
    const provider = createFeatureManagementProvider({})
    assert.equal(await evaluate(t.name, provider, true), false)
})

test("createFeatureManagementProvider_noSdkKeyEnvFlagInvalid_flagOff", async (t) => {
    const provider = createFeatureManagementProvider({ [SLOWDOWN_VAR]: "yes" })
    assert.equal(await evaluate(t.name, provider, true), false)
})

test("createFeatureManagementProvider_malformedSdkKey_returnsUndefined", () => {
    assert.equal(
        createFeatureManagementProvider({
            [SDK_KEY_ENV]: "dt01.web_us_not-a-server-key",
        }),
        undefined
    )
})

test("createFeatureManagementProvider_sdkKeySet_returnsDynatraceProvider", () => {
    const provider = createFeatureManagementProvider({
        [SDK_KEY_ENV]: FAKE_SDK_KEY,
    })
    assert.ok(provider instanceof DynatraceProvider)
})

test("createFeatureManagementProvider_sdkKeyAndEnvFlagSet_returnsDynatraceProvider", () => {
    const provider = createFeatureManagementProvider({
        [SDK_KEY_ENV]: FAKE_SDK_KEY,
        [SLOWDOWN_VAR]: "true",
    })
    assert.ok(provider instanceof DynatraceProvider)
})
