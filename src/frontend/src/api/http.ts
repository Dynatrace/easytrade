export class ApiError extends Error {
    readonly status: number
    readonly url: string
    /** The parsed JSON body of the error response, when it had one. */
    readonly body: unknown

    constructor(status: number, url: string, body?: unknown) {
        super(`HTTP ${status} for ${url}`)
        this.name = "ApiError"
        this.status = status
        this.url = url
        this.body = body
    }

    /** The `message` of a JSON error body, as the broker sends it for rejected requests. */
    get serverMessage(): string | undefined {
        const message = (this.body as { message?: unknown } | null | undefined)
            ?.message
        return typeof message === "string" && message !== ""
            ? message
            : undefined
    }
}

/** True for application/json and any +json type, such as ASP.NET's application/problem+json. */
function hasJsonBody(response: Response): boolean {
    const type = (response.headers.get("Content-Type") ?? "")
        .split(";")[0]
        .trim()
        .toLowerCase()
    return type === "application/json" || type.endsWith("+json")
}

async function readErrorBody(response: Response): Promise<unknown> {
    // Not every error has a JSON body (a proxy error page, an empty 404), and that
    // is normal: only a response that says it is JSON is read.
    if (!hasJsonBody(response)) {
        return undefined
    }
    try {
        return await response.json()
    } catch (error) {
        console.warn("Error response says it is JSON but isn't", error)
        return undefined
    }
}

export const services = {
    user: () => `${window.location.origin}/user-service/api`,
    broker: () => `${window.location.origin}/broker-service/v1`,
    pricing: () => `${window.location.origin}/pricing-service/v1`,
    creditCard: () => `${window.location.origin}/credit-card-order-service/v1`,
}

const JSON_HEADERS = {
    Accept: "application/json",
    "Content-Type": "application/json",
}

const XML_HEADERS = {
    Accept: "application/xml",
    "Content-Type": "application/xml",
}

async function request(
    url: string,
    init: RequestInit,
    /** Statuses to treat as a normal response rather than an error. */
    allowStatus: readonly number[] = []
): Promise<Response> {
    const response = await fetch(url, init)
    if (!response.ok && !allowStatus.includes(response.status)) {
        throw new ApiError(response.status, url, await readErrorBody(response))
    }
    return response
}

export async function getJson<T>(url: string): Promise<T> {
    const response = await request(url, { headers: JSON_HEADERS })
    return (await response.json()) as T
}

export async function postJson<T>(url: string, body: unknown): Promise<T> {
    const response = await request(url, {
        method: "POST",
        headers: JSON_HEADERS,
        body: JSON.stringify(body),
    })
    return (await response.json()) as T
}

/** POST for endpoints that return no body. */
export async function post(url: string, body: unknown): Promise<void> {
    await request(url, {
        method: "POST",
        headers: JSON_HEADERS,
        body: JSON.stringify(body),
    })
}

export async function put<T>(
    url: string,
    body: unknown
): Promise<T | undefined> {
    const response = await request(url, {
        method: "PUT",
        headers: JSON_HEADERS,
        body: JSON.stringify(body),
    })
    const text = await response.text()
    return text ? (JSON.parse(text) as T) : undefined
}

export async function del(url: string): Promise<void> {
    await request(url, { method: "DELETE", headers: JSON_HEADERS })
}

/** Returns the raw body so the caller can hand it to its own XML parser. */
export async function getXml(
    url: string,
    allowStatus: readonly number[] = []
): Promise<string> {
    const response = await request(url, { headers: XML_HEADERS }, allowStatus)
    return await response.text()
}

export async function getJsonWithTimeout<T>(
    url: string,
    timeoutMs: number
): Promise<T> {
    const controller = new AbortController()
    const timer = setTimeout(() => controller.abort(), timeoutMs)
    try {
        const response = await request(url, {
            headers: { Accept: "application/json" },
            signal: controller.signal,
        })
        return (await response.json()) as T
    } finally {
        clearTimeout(timer)
    }
}
