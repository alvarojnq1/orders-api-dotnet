# Público por definição: é a porta de entrada da API.
#trivy:ignore:AWS-0053
resource "aws_lb" "main" {
  name                       = var.project
  drop_invalid_header_fields = true
  load_balancer_type         = "application"
  subnets                    = aws_subnet.public[*].id
  security_groups            = [aws_security_group.alb.id]
}

resource "aws_lb_target_group" "api" {
  name        = "${var.project}-api"
  port        = 8080
  protocol    = "HTTP"
  vpc_id      = aws_vpc.main.id
  target_type = "ip"

  health_check {
    path    = "/health"
    matcher = "200"
  }

  deregistration_delay = 30
}

# Só HTTP: HTTPS exige um domínio próprio para emitir o certificado no ACM.
# Com domínio: listener 443 + aws_acm_certificate, e o 80 redireciona para o 443.
#trivy:ignore:AWS-0054
resource "aws_lb_listener" "http" {
  load_balancer_arn = aws_lb.main.arn
  port              = 80
  protocol          = "HTTP"

  default_action {
    type             = "forward"
    target_group_arn = aws_lb_target_group.api.arn
  }
}
