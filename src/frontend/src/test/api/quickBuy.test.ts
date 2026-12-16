import { quickBuy } from "../../api/transaction"

// The broker sends JSON errors with this content type.
const JSON_TYPE = "application/json; charset=utf-8"

function respondWith(status: number, body: string, contentType = "text/html") {
    vi.stubGlobal(
        "fetch",
        vi.fn().mockResolvedValue(
            new Response(body, {
                status,
                headers: { "Content-Type": contentType },
            })
        )
    )
}

describe("quickBuy", () => {
    beforeEach(() => {
        vi.spyOn(console, "error").mockImplementation(() => undefined)
        vi.spyOn(console, "warn").mockImplementation(() => undefined)
        vi.spyOn(console, "log").mockImplementation(() => undefined)
    })

    afterEach(() => {
        vi.unstubAllGlobals()
        vi.restoreAllMocks()
    })

    it("returns no error when the broker accepts the order", async () => {
        respondWith(200, "{}", JSON_TYPE)

        expect(await quickBuy("a", "i", 5)).toEqual({})
    })

    it("returns the broker's message when it rejects the order with a 400", async () => {
        respondWith(
            400,
            JSON.stringify({
                statusCode: 400,
                message:
                    "Order value 4200.00 exceeds the order limit of 100.00",
                orderValue: 4200,
                orderLimit: 100,
            }),
            JSON_TYPE
        )

        expect(await quickBuy("a", "i", 5)).toEqual({
            error: "Order value 4200.00 exceeds the order limit of 100.00",
        })
    })

    it("returns the generic error when a 400 has no JSON body", async () => {
        respondWith(400, "<html>Bad Request</html>")

        expect(await quickBuy("a", "i", 5)).toEqual({
            error: "There was an error when creating transaction.",
        })
    })

    it("returns the generic error for a server failure, whatever its message", async () => {
        respondWith(
            503,
            JSON.stringify({ message: "database is down" }),
            JSON_TYPE
        )

        expect(await quickBuy("a", "i", 5)).toEqual({
            error: "There was an error when creating transaction.",
        })
    })
})
