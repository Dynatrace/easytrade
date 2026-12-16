import { ApiError, getJson } from "../../api/http"

function respondWith(status: number, body: string, contentType: string) {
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

async function errorOf(request: Promise<unknown>): Promise<ApiError> {
    const error: unknown = await request.catch((e: unknown) => e)
    expect(error).toBeInstanceOf(ApiError)
    return error as ApiError
}

describe("ApiError body", () => {
    afterEach(() => {
        vi.unstubAllGlobals()
        vi.restoreAllMocks()
    })

    it("carries the message of a JSON error body", async () => {
        respondWith(
            400,
            JSON.stringify({ message: "Not enough money" }),
            "application/json; charset=utf-8"
        )

        const error = await errorOf(getJson("/broker"))

        expect(error.serverMessage).toBe("Not enough money")
    })

    it("carries the message of a problem+json error body", async () => {
        respondWith(
            400,
            JSON.stringify({ title: "Bad Request", message: "Invalid amount" }),
            "application/problem+json; charset=utf-8"
        )

        const error = await errorOf(getJson("/broker"))

        expect(error.serverMessage).toBe("Invalid amount")
    })

    it("has no body when the error response isn't JSON", async () => {
        respondWith(502, "<html>Bad Gateway</html>", "text/html")

        const error = await errorOf(getJson("/broker"))

        expect(error.body).toBeUndefined()
    })

    it("logs nothing when the error response isn't JSON", async () => {
        const warn = vi
            .spyOn(console, "warn")
            .mockImplementation(() => undefined)
        respondWith(502, "<html>Bad Gateway</html>", "text/html")

        await errorOf(getJson("/broker"))

        expect(warn).not.toHaveBeenCalled()
    })
})
