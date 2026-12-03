output "api_url" {
  description = "URL pública da API."
  value       = "http://${aws_lb.main.dns_name}"
}

output "ecr_repositories" {
  description = "Para onde o deploy envia as imagens."
  value       = { for k, r in aws_ecr_repository.app : k => r.repository_url }
}

output "ecs_cluster" {
  value = aws_ecs_cluster.main.name
}

output "migrate_task_definition" {
  value = aws_ecs_task_definition.migrate.family
}

output "github_deploy_role_arn" {
  description = "Coloque no repo do GitHub como variável AWS_DEPLOY_ROLE_ARN."
  value       = aws_iam_role.deploy.arn
}
