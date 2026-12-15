FROM ollama/ollama:latest

ENV OLLAMA_MODELS=/opt/ollama/models

RUN set -eu; \
    ollama serve & \
    server_pid=$!; \
    trap 'kill "$server_pid" 2>/dev/null || true' EXIT; \
    for attempt in $(seq 1 30); do \
        if ollama list >/dev/null 2>&1; then break; fi; \
        sleep 1; \
    done; \
    ollama pull qwen2.5:0.5b; \
    ollama pull qwen2.5-coder:1.5b; \
    ollama pull qwen2.5:3b; \
    ollama pull qwen3:4b-instruct
