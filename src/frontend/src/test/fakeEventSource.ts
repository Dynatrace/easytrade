type Listener = (event: MessageEvent<string>) => void

/** Stand-in for the browser's EventSource, which jsdom doesn't have. */
export class FakeEventSource {
    static instances: FakeEventSource[] = []

    readonly url: string
    closed = false
    private readonly listeners = new Map<string, Set<Listener>>()

    constructor(url: string) {
        this.url = url
        FakeEventSource.instances.push(this)
    }

    addEventListener(type: string, listener: Listener) {
        const forType = this.listeners.get(type) ?? new Set<Listener>()
        forType.add(listener)
        this.listeners.set(type, forType)
    }

    removeEventListener(type: string, listener: Listener) {
        this.listeners.get(type)?.delete(listener)
    }

    close() {
        this.closed = true
    }

    /** Delivers a server-sent event to the listeners of its type. */
    emit(type: string, data: string) {
        const event = new MessageEvent<string>(type, { data })
        this.listeners.get(type)?.forEach((listener) => listener(event))
    }

    static reset() {
        FakeEventSource.instances = []
    }
}
