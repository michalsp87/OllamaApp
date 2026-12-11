terraform {
  backend "gcs" {
    bucket = "ollamaapp-test-tfstate"
    prefix = "terraform/state"
  }
}
