variable "resource_group_name" {
  description = "Nome do Resource Group"
  default     = "vollmed"
}

variable "location" {
  description = "Região do Azure"
  default     = "eastus"
}

variable "storage_account_name" {
  description = "Nome da Storage Account (somente minúsculas e números)"
  default     = "vollmedfuncstorage"
}

variable "function_app_name" {
  description = "Nome da Azure Function"eyJlMmJmYjczMC1lY2FhLTExZTYtOGY4OC0zNDM2M2JjN2M0YzAiOnsiY3JlYXRlIjo1NDAwMDAwMDAwMDAwLCJkZWxldGUiOjU0MDAwMDAwMDAwMDAsInJlYWQiOjMwMDAwMDAwMDAwMCwidXBkYXRlIjo1NDAwMDAwMDAwMDAwfSwic2NoZW1hX3ZlcnNpb24iOiIwIn0
  default     = "vollmed-functionapp"
}

variable "app_service_plan_name" {
  description = "Nome do App Service Plan"
  default     = "plan-vollmed-linux"
}