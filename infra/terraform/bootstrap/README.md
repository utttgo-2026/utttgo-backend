# Terraform State Bootstrap

This directory creates the remote backend dependencies for the parent
`infra/terraform` stack:

- Versioned private S3 bucket with SSE-S3 encryption.
- DynamoDB on-demand table keyed by `LockID` for Terraform locking.

This bootstrap deliberately uses Terraform's default local backend. Its local
state must be kept outside Git and backed up before any change. Do not add an
S3 backend block here, because the bootstrap resources must exist before the
parent stack can use the remote backend.

Example commands, after setting a unique bucket name in a local ignored
`terraform.tfvars`:

```powershell
terraform -chdir=infra/terraform/bootstrap init
terraform -chdir=infra/terraform/bootstrap plan -var-file=terraform.tfvars
terraform -chdir=infra/terraform/bootstrap apply -var-file=terraform.tfvars
```

The `apply` above is intentionally not run by repository automation for this
task. Record the resulting bucket and table names and pass them to the parent
stack through `-backend-config` during the manual migration described in
