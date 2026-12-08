# Ollama Chat

Mały czat AI: **React** (frontend) → **.NET 10 Web API** (backend) → **Ollama** w Dockerze z modelem **Qwen** (`qwen2.5:0.5b` — domyślnie, ~400 MB).

```
React (Vite :5173)  ──/api──▶  .NET API (:5080)  ──▶  Ollama container (:11434)  ──▶  qwen2.5:0.5b
```

## Struktura

```
OllamaApp/
├─ docker-compose.yml          # ollama + pobranie modelu + backend
├─ backend/OllamaApp.Api/      # .NET 10 Web API (proxy do Ollamy, konwersacje, streaming)
└─ frontend/                   # React + Vite + TypeScript (UI czatu)
```

## Wymagania

- Docker Desktop (z uruchomionym silnikiem)
- .NET SDK 10
- Node.js 20+

## 1. Uruchom Ollamę z modelem Qwen (Docker)

```powershell
docker compose up -d --build
```

To polecenie:
1. uruchamia kontener `ollama` (z healthcheckiem),
2. pobiera model `qwen2.5:0.5b` do wolumenu `ollama-data` (kontener `ollama-pull`, jednorazowy),
3. buduje i startuje backend `api` na porcie **5080**.

Postęp pobierania modelu:

```powershell
docker compose logs -f ollama-pull
```

Sprawdzenie, czy model jest dostępny:

```powershell
docker compose exec ollama ollama list
```

Test modelu z konsoli:

```powershell
docker compose exec ollama ollama run qwen2.5:0.5b "Cześć, kim jesteś?"
```

### Inny model (opcjonalnie)

Model ustawiasz zmienną `OLLAMA_MODEL` (w PowerShellu, przed `up`):

```powershell
$env:OLLAMA_MODEL = "qwen2.5:1.5b"
docker compose up -d --build
```

Akceptowalne mniejsze/większe warianty: `qwen2.5:0.5b`, `qwen2.5:1.5b`, `qwen2.5:3b`, `qwen3:0.6b`.

### GPU (opcjonalnie)

Jeśli masz kartę NVIDIA i [NVIDIA Container Toolkit](https://docs.nvidia.com/datacenter/cloud-native/container-toolkit/latest/install-guide.html), odkomentuj sekcję `deploy` w `docker-compose.yml`.

### Zatrzymanie

```powershell
docker compose down          # zatrzymaj (model zostaje w wolumenie)
docker compose down -v       # zatrzymaj i usuń również pobrane modele
```

## 2. Backend (.NET) — tylko gdy uruchamiasz go poza Dockerem

Ollama dalej działa w Dockerze, więc backend łączy się z `localhost:11434` (domyślnie w `appsettings.json`):

```powershell
cd backend/OllamaApp.Api
dotnet run
```

API wystartuje na `http://localhost:5080`. Swagger nie jest dodany — endpointy opisane są poniżej.

## 3. Frontend (React)

```powershell
cd frontend
npm install
npm run dev
```

Otwórz **http://localhost:5173**. Vite przekazuje `/api` do backendu (`http://localhost:5080`).

## Endpointy API

| Metoda | Ścieżka | Opis |
|---|---|---|
| GET | `/api/health` | Status backendu i połączenia z Ollamą |
| GET | `/api/models` | Lista modeli zainstalowanych w Ollamie |
| GET | `/api/conversations` | Lista czatów (podsumowania) |
| POST | `/api/conversations` | Nowy czat `{ title?, model?, systemPrompt? }` |
| GET | `/api/conversations/{id}` | Czat z całą historią |
| PATCH | `/api/conversations/{id}` | Zmiana nazwy `{ title }` |
| DELETE | `/api/conversations/{id}` | Usunięcie czatu |
| POST | `/api/conversations/{id}/messages` | Wiadomość `{ content }` — pełna odpowiedź naraz |
| POST | `/api/conversations/{id}/messages/stream` | Wiadomość `{ content }` — odpowiedź strumieniowana (plain text) |

Przykład (PowerShell):

```powershell
Invoke-RestMethod http://localhost:5080/api/health
$c = Invoke-RestMethod -Method Post http://localhost:5080/api/conversations -ContentType 'application/json' -Body '{}'
Invoke-RestMethod -Method Post "http://localhost:5080/api/conversations/$($c.id)/messages" -ContentType 'application/json' -Body '{"content":"Hej! Co potrafisz?"}'
```

## Konfiguracja backendu

`backend/OllamaApp.Api/appsettings.json` (sekcja `Ollama`):

- `BaseUrl` — adres Ollamy (`http://localhost:11434` lokalnie, `http://ollama:11434` w Dockerze — ustawiane przez compose)
- `Model` — domyślny model (`qwen2.5:0.5b`)
- `SystemPrompt` — prompt systemowy nowych czatów

Każdą wartość można nadpisać zmienną środowiskową, np. `Ollama__Model=qwen2.5:1.5b`.

## Wdrożenie na Azure

Infrastruktura jako kod (Bicep w `infra/`) i workflowy GitHub Actions: **Deploy to Azure** tworzy grupę zasobów z frontem (Static Web Apps) oraz kontenerami API i Ollamy (Container Apps), **Destroy Azure resources** usuwa wszystko. Jednorazowa konfiguracja i opis: [docs/azure.md](docs/azure.md).

Frontend w buildzie produkcyjnym woła API spod adresu z `VITE_API_BASE_URL` (ustawia go workflow). Lokalnie zmienna jest pusta i działa proxy Vite.

## Uwagi

- Konwersacje trzymane są **w pamięci** backendu — po restarcie API znikają. Do trwałego zapisu wystarczy podmienić `ConversationStore` na bazę danych.
- Na CPU model 0.5b odpowiada szybko, ale większe modele mogą być wolne bez GPU.
