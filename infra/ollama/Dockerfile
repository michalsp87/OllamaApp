# syntax=docker/dockerfile:1
#
# Ollama image with the model baked in, for Azure Container Apps.
# The container starts with the model already on disk, so there is no download
# after scale-from-zero and no persistent volume is needed.
#
# Build locally:
#   docker build -t ollamaapp-ollama --build-arg OLLAMA_MODEL=qwen2.5:0.5b infra/ollama

ARG OLLAMA_VERSION=latest
FROM ollama/ollama:${OLLAMA_VERSION}

ARG OLLAMA_MODEL=qwen2.5:0.5b
ENV OLLAMA_MODEL=${OLLAMA_MODEL} \
    OLLAMA_HOST=0.0.0.0:11434 \
    # Keep the model in memory for as long as the replica lives (it scales to zero anyway).
    OLLAMA_KEEP_ALIVE=-1

# Start a temporary server, wait until it answers, pull the model, stop the server.
RUN set -eu; \
    ollama serve > /tmp/ollama-build.log 2>&1 & \
    pid=$!; \
    for i in $(seq 1 60); do ollama list > /dev/null 2>&1 && break; sleep 1; done; \
    ollama pull "${OLLAMA_MODEL}"; \
    ollama list; \
    kill "$pid"; \
    wait "$pid" || true; \
    rm -f /tmp/ollama-build.log

EXPOSE 11434
# ENTRYPOINT ["/bin/ollama"] and CMD ["serve"] come from the base image.
