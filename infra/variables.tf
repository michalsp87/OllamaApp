variable "project_id" {
  type    = string
  default = "ollamaapp-test"
}

variable "region" {
  type    = string
  default = "europe-central2"
}

variable "github_repository" {
  type    = string
  default = "michalsp87/OllamaApp"
}

variable "github_repository_id" {
  type    = string
  default = "1477717436"
}

variable "image_tag" {
  type    = string
  default = "563d1b4a8ae145e86d32388a46c793a25d9a8714"
}

variable "ollama_model" {
  type    = string
  default = "qwen2.5:0.5b"
}

variable "google_client_id" {
  type    = string
  default = ""
}

variable "allowed_email" {
  type      = string
  default   = ""
  sensitive = true
}
