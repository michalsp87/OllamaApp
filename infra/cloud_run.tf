locals {
  image_prefix = "ghcr.io/${lower(split("/", var.github_repository)[0])}"

  frontend_origins = [
    "https://${var.project_id}.web.app",
    "https://${var.project_id}.firebaseapp.com",
  ]
}

resource "google_service_account" "cloud_run" {
  account_id   = "ollamaapp-run"
  display_name = "OllamaApp Cloud Run runtime"

  depends_on = [google_project_service.apis]
}

resource "google_cloud_run_v2_service" "app" {
  name                = "ollamaapp"
  location            = var.region
  ingress             = "INGRESS_TRAFFIC_ALL"
  deletion_protection = false

  template {
    service_account = google_service_account.cloud_run.email
    timeout         = "900s"

    scaling {
      min_instance_count = 0
      max_instance_count = 1
    }

    containers {
      name       = "api"
      image      = "${local.image_prefix}/ollamaapp-api:${var.image_tag}"
      depends_on = ["ollama"]

      ports {
        container_port = 8080
      }

      env {
        name  = "URLS"
        value = "http://+:8080"
      }

      env {
        name  = "Ollama__BaseUrl"
        value = "http://localhost:11434"
      }

      env {
        name  = "Ollama__Model"
        value = var.ollama_model
      }

      env {
        name  = "Auth__GoogleClientId"
        value = var.google_client_id
      }

      env {
        name  = "Auth__AllowedEmails__0"
        value = var.allowed_email
      }

      dynamic "env" {
        for_each = local.frontend_origins
        content {
          name  = "Cors__Origins__${env.key}"
          value = env.value
        }
      }

      resources {
        limits = {
          cpu    = "1"
          memory = "512Mi"
        }
        cpu_idle          = true
        startup_cpu_boost = true
      }
    }

    containers {
      name  = "ollama"
      image = "${local.image_prefix}/ollamaapp-ollama:${var.image_tag}"

      env {
        name  = "OLLAMA_MAX_LOADED_MODELS"
        value = "2"
      }

      resources {
        limits = {
          cpu    = "4"
          memory = "8Gi"
        }
        cpu_idle          = true
        startup_cpu_boost = true
      }

      startup_probe {
        tcp_socket {
          port = 11434
        }
        period_seconds    = 2
        failure_threshold = 60
      }
    }
  }

  lifecycle {
    ignore_changes = [
      client,
      client_version,
      template[0].containers[0].image,
      template[0].containers[1].image,
    ]
  }

  depends_on = [google_project_service.apis]
}

resource "google_cloud_run_v2_service_iam_member" "public" {
  count = var.google_client_id != "" ? 1 : 0

  name     = google_cloud_run_v2_service.app.name
  location = google_cloud_run_v2_service.app.location
  role     = "roles/run.invoker"
  member   = "allUsers"

  depends_on = [google_project_iam_member.github_actions]
}
