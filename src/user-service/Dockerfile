FROM golang:1.26.10-alpine3.24@sha256:a2012b4a1d1f9f7e9f44e0d39b805a901e856b1dd80b4e6ee4338db547050308 AS build

RUN apk add --no-cache gcc libc-dev git protoc protobuf-dev

RUN go install google.golang.org/protobuf/cmd/protoc-gen-go@latest \
    && go install google.golang.org/grpc/cmd/protoc-gen-go-grpc@latest

WORKDIR /src
COPY ["proto/", "proto/"]
COPY ["user-service/go.mod", "user-service/go.sum", "user-service/"]

WORKDIR /src/user-service
RUN go mod download \
    && go mod verify

COPY ["user-service/", "./"]

RUN PATH="$PATH:$(go env GOPATH)/bin" sh generate-proto.sh

RUN go test ./... \
    && go build -ldflags '-linkmode=external' -o user-service

FROM alpine:3.24.1@sha256:28bd5fe8b56d1bd048e5babf5b10710ebe0bae67db86916198a6eec434943f8b

RUN apk upgrade --no-cache \
    && addgroup -S -g 10001 easytrade \
    && adduser -S -D -H -h /nonexistent -s /sbin/nologin -u 10001 -G easytrade easytrade
WORKDIR /app
USER 10001:10001

ENV GIN_MODE=release

COPY --from=build ["/src/user-service/user-service", "."]

EXPOSE 8080

CMD ["./user-service"]
