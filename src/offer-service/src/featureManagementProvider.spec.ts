import { strict as assert } from "node:assert"
import { after, test } from "node:test"
import { DynatraceProvider } from "@dynatrace/openfeature-provider-node"
import {
    OpenFeature,
    Provider,
    TypedInMemoryProvider,
} from "@openfeature/server-sdk"
import { ENV_FLAG_VARIABLES } from "./environmentFlags"
import {
    SDK_KEY_ENV,
    createFeatureManagementProvider,
} from "./featureManagementProvider"

// Shut down the providers the tests register under their own domains.
after(() => OpenFeature.clearProviders())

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

// The expected flag -> variable mapping, written out by hand on purpose: a typo in
// the service's own table must fail here rather than silently leave a pattern off.
const EXPECTED_ENV_VARS: Readonly<Record<string, string>> = {
    db_not_responding: "ENABLE_DB_NOT_RESPONDING",
    ergo_aggregator_slowdown: "ENABLE_ERGO_AGGREGATOR_SLOWDOWN",
    factory_crisis: "ENABLE_FACTORY_CRISIS",
    high_cpu_usage: "ENABLE_HIGH_CPU_USAGE",
    credit_card_meltdown: "ENABLE_CREDIT_CARD_MELTDOWN",
    credit_card_memory_leak: "ENABLE_CREDIT_CARD_MEMORY_LEAK",
    credit_card_validation: "ENABLE_CREDIT_CARD_VALIDATION",
}

// Evaluates every flag through OpenFeature. Each default is the opposite of the
// expected value, so a flag missing from the provider fails the comparison.
async function evaluateEveryFlag(
    domain: string,
    provider: Provider | undefined,
    onlyOn: string
): Promise<Record<string, boolean>> {
    assert.ok(provider !== undefined, "expected a provider")
    await OpenFeature.setProviderAndWait(domain, provider)
    const client = OpenFeature.getClient(domain)
    const values: Record<string, boolean> = {}
    for (const flag of Object.keys(EXPECTED_ENV_VARS)) {
        values[flag] = await client.getBooleanValue(flag, flag !== onlyOn)
    }
    return values
}

for (const [flag, variable] of Object.entries(EXPECTED_ENV_VARS)) {
    test(`createFeatureManagementProvider_noSdkKeyOnly_${flag}_flagOnOthersOff`, async (t) => {
        const provider = createFeatureManagementProvider({ [variable]: "true" })
        const expected = Object.fromEntries(
            Object.keys(EXPECTED_ENV_VARS).map((other) => [
                other,
                other === flag,
            ])
        )
        assert.deepEqual(
            await evaluateEveryFlag(t.name, provider, flag),
            expected
        )
    })
}

test("ENV_FLAG_VARIABLES_always_matchesExpectedMapping", () => {
    assert.deepEqual(ENV_FLAG_VARIABLES, EXPECTED_ENV_VARS)
})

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
