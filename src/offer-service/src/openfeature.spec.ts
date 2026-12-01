import { strict as assert } from "node:assert"
import { test } from "node:test"
import { DynatraceProvider } from "@dynatrace/openfeature-provider-node"
import { SDK_KEY_ENV, createFeatureManagementProvider } from "./openfeature"

// Well-formed but fake SDK key; nothing is fetched in these tests.
const FAKE_SDK_KEY =
    "dt01.server_us_abcdefghij12.0123456789abcdef0123456789abcdef_abcdef1234"

test("createFeatureManagementProvider_noSdkKey_returnsUndefined", () => {
    assert.equal(createFeatureManagementProvider({}), undefined)
})

test("createFeatureManagementProvider_blankSdkKey_returnsUndefined", () => {
    assert.equal(createFeatureManagementProvider({ [SDK_KEY_ENV]: " " }), undefined)
})

test("createFeatureManagementProvider_malformedSdkKey_returnsUndefined", () => {
    assert.equal(
        createFeatureManagementProvider({ [SDK_KEY_ENV]: "dt01.web_us_not-a-server-key" }),
        undefined
    )
})

test("createFeatureManagementProvider_sdkKeySet_returnsDynatraceProvider", () => {
    const provider = createFeatureManagementProvider({ [SDK_KEY_ENV]: FAKE_SDK_KEY })
    assert.ok(provider instanceof DynatraceProvider)
})
