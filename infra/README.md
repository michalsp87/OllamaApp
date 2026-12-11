# Infrastructure

Terraform for the GCP project `ollamaapp-test`. State is stored in the `ollamaapp-test-tfstate` bucket (created manually, versioning on).

```bash
gcloud auth application-default login
cd infra
terraform init
terraform plan
```

Commit `.terraform.lock.hcl` after the first `terraform init`.
