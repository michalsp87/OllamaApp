# Wdrożenie na Azure

Cała aplikacja w Azure powstaje z kodu (Bicep) i jest wdrażana przez GitHub Actions. Plan i diagram: wiki **Architecture** oraz issue #5.

```
Static Web Apps (Free)  ──HTTPS + token Google──▶  Container App "ollamaapp-api" (publiczny, 0–1 replik)
   frontend React                                        │ http://ollamaapp-ollama (tylko wewnątrz środowiska)
                                                         ▼
                                     Container App "ollamaapp-ollama" (2 vCPU / 4 GiB, model w obrazie, 0–1 replik)
```

## Co jest w repo

| Plik | Co robi |
|---|---|
| `infra/ollama/Dockerfile` | Obraz Ollamy z modelem w środku (`OLLAMA_MODEL`, domyślnie `qwen2.5:0.5b`), więc po starcie od zera nic się nie pobiera |
| `infra/main.bicep` | Poziom subskrypcji: grupa zasobów `rg-ollamaapp-prod` + moduł z zasobami |
| `infra/modules/app.bicep` | Log Analytics (limit 0,1 GB/dzień), Container Apps Environment (Consumption), Container Apps `ollamaapp-ollama` i `ollamaapp-api`, Static Web App (Free) |
| `.github/workflows/images.yml` | Build i push obrazów `ollamaapp-api` i `ollamaapp-ollama` do GHCR (tag = SHA commita + `latest`) |
| `.github/workflows/deploy.yml` | **Deploy to Azure** (ręcznie): obrazy → logowanie OIDC → `what-if` → `create` → build frontu z adresem API → upload do Static Web Apps → test `/api/health` |
| `.github/workflows/destroy.yml` | **Destroy Azure resources** (ręcznie, wpisz `DELETE`): usuwa całą grupę zasobów |

## Jednorazowe przygotowanie (ręcznie)

### 1. Subskrypcja i budżet

1. Przejdź na pay-as-you-go (konto free po 30 dniach wyłącza usługi).
2. **Cost Management → Budgets → Add**: 20 zł miesięcznie, alert e-mail np. przy 50%, 80% i 100%.

> Budżet tylko powiadamia, nie wyłącza zasobów. Gdy nie używasz aplikacji, uruchom **Destroy Azure resources**.

### 2. Entra ID: aplikacja z federated credential (OIDC)

W Azure Cloud Shell (Bash) albo lokalnie z `az login`:

```bash
SUB_ID=$(az account show --query id -o tsv)
TENANT_ID=$(az account show --query tenantId -o tsv)

APP_ID=$(az ad app create --display-name github-ollamaapp-deploy --query appId -o tsv)
az ad sp create --id "$APP_ID"

# GitHub Actions z gałęzi main może się logować bez hasła
az ad app federated-credential create --id "$APP_ID" --parameters '{
  "name": "github-main",
  "issuer": "https://token.actions.githubusercontent.com",
  "subject": "repo:michalsp87/OllamaApp:ref:refs/heads/main",
  "audiences": ["api://AzureADTokenExchange"]
}'

az role assignment create --assignee "$APP_ID" --role Contributor --scope "/subscriptions/$SUB_ID"

echo "AZURE_CLIENT_ID=$APP_ID"
echo "AZURE_TENANT_ID=$TENANT_ID"
echo "AZURE_SUBSCRIPTION_ID=$SUB_ID"
```

Federated credential pasuje tylko do uruchomień z gałęzi `main`. Workflowy uruchamiaj więc z `main` (po merge tego PR).

### 3. Sekrety i zmienne w GitHub

**Settings → Secrets and variables → Actions**

| Rodzaj | Nazwa | Wartość |
|---|---|---|
| Secret | `AZURE_CLIENT_ID` | z kroku 2 |
| Secret | `AZURE_TENANT_ID` | z kroku 2 |
| Secret | `AZURE_SUBSCRIPTION_ID` | z kroku 2 |
| Variable | `GOOGLE_CLIENT_ID` | Client ID z Google Cloud Console (issue #3) |
| Variable | `ALLOWED_EMAIL` | Twój mail Google, który ma dostęp do czatu |
| Secret (opcjonalnie) | `GHCR_PULL_TOKEN` | PAT z `read:packages`, tylko gdy pakiety GHCR zostają prywatne |

### 4. Pakiety GHCR publiczne (zalecane, za darmo)

Po pierwszym uruchomieniu workflow pakiety `ollamaapp-api` i `ollamaapp-ollama` pojawią się w GitHub (profil → **Packages**) jako **prywatne**. Azure nie pobierze ich bez hasła, więc pierwszy deploy może się zatrzymać na tworzeniu Container Apps. Wtedy:

- dla obu pakietów: **Package settings → Change visibility → Public**, i uruchom deploy ponownie,
- albo zostaw je prywatne i dodaj sekret `GHCR_PULL_TOKEN`.

Kod i obrazy nie zawierają sekretów (Client ID Google i mail są ustawiane w Azure jako zmienne środowiskowe).

## Wdrożenie

**Actions → Deploy to Azure → Run workflow** (gałąź `main`). Parametry: region (domyślnie `westeurope`), model, nazwa grupy zasobów.

Na końcu w podsumowaniu runu są adresy frontu i API.

### Po pierwszym wdrożeniu

1. Dopisz adres frontu (`https://<nazwa>.azurestaticapps.net`) w Google Cloud Console → klient OAuth → **Authorized JavaScript origins**.
2. CORS backendu ustawia się sam (Bicep wpisuje adres Static Web App do `Cors__Origins__0`).

Kolejne wdrożenia zachowują te same adresy. Po **Destroy** i ponownym **Deploy** Azure nadaje Static Web App nową, losową domenę `*.azurestaticapps.net`, więc trzeba ją znowu dopisać w Google.

## Usunięcie

**Actions → Destroy Azure resources → Run workflow**, w polu `confirm` wpisz `DELETE`. Usuwa całą grupę zasobów. Obrazy w GHCR zostają.

## Koszty i ograniczenia

- Obie Container Apps skalują się do zera. Darmowy limit planu Consumption: 180 000 vCPU-s i 360 000 GiB-s miesięcznie, czyli ok. 25 h pracy Ollamy (2 vCPU / 4 GiB).
- Pierwsza wiadomość po bezczynności czeka na start obu kontenerów: od kilkunastu sekund do ok. minuty.
- Ingress Container Apps przerywa zapytanie po ok. 240 s. Przy wolnym modelu używaj streamingu (frontend już to robi).
- Konwersacje są w pamięci API, więc znikają, gdy API skaluje się do zera.
- Log Analytics ma limit 0,1 GB dziennie (pierwsze 5 GB miesięcznie jest za darmo).
- Static Web Apps Free i GHCR: 0 zł.

## Typowe problemy

| Objaw | Przyczyna |
|---|---|
| `AADSTS70021: No matching federated identity record` | Workflow uruchomiony z innej gałęzi niż `main` albo literówka w `subject` |
| Container App nie startuje, w logach `unauthorized` / `denied` przy pobieraniu obrazu | Pakiet GHCR jest prywatny (krok 4) |
| `The subscription is not registered to use namespace Microsoft.App` | Workflow rejestruje dostawców sam; jeśli brak uprawnień, zarejestruj ręcznie: `az provider register -n Microsoft.App` |
| Brak quota na 2 vCPU w regionie | Uruchom deploy z innym regionem (np. `northeurope`, `swedencentral`) |
| W przeglądarce błąd CORS | Front wdrożony z innym adresem API niż ten w Bicep; uruchom deploy jeszcze raz |
| `Error 400: origin_mismatch` przy logowaniu Google | Adres frontu nie jest w Authorized JavaScript origins |
