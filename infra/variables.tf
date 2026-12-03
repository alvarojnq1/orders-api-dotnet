variable "project" {
  description = "Prefixo dos nomes de todos os recursos."
  type        = string
  default     = "orders-api"
}

variable "region" {
  description = "Região AWS (us-east-1 costuma ser a mais barata)."
  type        = string
  default     = "us-east-1"
}

variable "image_tag" {
  description = "Tag das imagens api/migrate no ECR (o deploy passa o SHA do commit)."
  type        = string
  default     = "latest"
}

variable "budget_email" {
  description = "E-mail que recebe o alerta de orçamento."
  type        = string
}

variable "monthly_budget_usd" {
  description = "Limite mensal de gasto antes do alerta."
  type        = number
  default     = 10
}
