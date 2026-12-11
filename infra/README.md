# Infrastruktura

Terraform dla projektu GCP `ollamaapp-test`. Stan trzymany jest w buckecie `ollamaapp-test-tfstate` (utworzony ręcznie, z wersjonowaniem).

```bash
gcloud auth application-default login
cd infra
terraform init
terraform plan
```

Po pierwszym `terraform init` dodaj do repo plik `.terraform.lock.hcl`.
