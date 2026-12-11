type Listener = (event: Event) => void

/** Stand-in for the browser's EventSource, which jsdom doesn't have. */
export class FakeEventSource {
    static readonly CONNECTING = 0
    static readonly OPEN = 1
    static readonly CLOSED = 2

    static instances: FakeEventSource[] = []

    readonly url: string
    readyState: number = FakeEventSource.CONNECTING
    private readonly listeners = new Map<string, Set<Listener>>()

    constructor(url: string) {
        this.url = url
        FakeEventSource.instances.push(this)
    }

    get closed() {
        return this.readyState === FakeEventSource.CLOSED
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
        this.readyState = FakeEventSource.CLOSED
    }

    /** The connection opened (again). */
    open() {
        this.readyState = FakeEventSource.OPEN
        this.dispatch(new Event("open"))
    }

    /** The connection dropped and the browser will retry it. */
    drop() {
        this.readyState = FakeEventSource.CONNECTING
        this.dispatch(new Event("error"))
    }

    /** The browser gave up, for example after a 502: it won't retry. */
    fail() {
        this.readyState = FakeEventSource.CLOSED
        this.dispatch(new Event("error"))
    }

    /** Delivers a server-sent event to the listeners of its type. */
    emit(type: string, data: string) {
        this.dispatch(new MessageEvent<string>(type, { data }))
    }

    private dispatch(event: Event) {
        this.listeners.get(event.type)?.forEach((listener) => listener(event))
    }

    static reset() {
        FakeEventSource.instances = []
    }

    static latest() {
        return FakeEventSource.instances[FakeEventSource.instances.length - 1]
    }
}
