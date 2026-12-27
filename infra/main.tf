terraform {
  required_version = ">= 1.10"
  required_providers {
    aws     = { source = "hashicorp/aws", version = "~> 6.0" }
    random  = { source = "hashicorp/random", version = "~> 3.0" }
    archive = { source = "hashicorp/archive", version = "~> 2.0" }
  }
  backend "s3" {
    key          = "shop.tfstate"
    region       = "eu-central-1"
    use_lockfile = true
  }
}

provider "aws" {
  region = "eu-central-1"
  default_tags { tags = { Project = "docker-shop" } }
}

variable "tag" {
  description = "Which image to run: the number of the commit"
  type        = string
}

variable "copies" {
  description = "How many copies of the API"
  type        = number
  default     = 1
}

data "aws_availability_zones" "all" { state = "available" }
data "aws_region" "here" {}

output "website" { value = "https://${aws_cloudfront_distribution.shop.domain_name}" }
output "bucket" { value = aws_s3_bucket.web.bucket }
output "distribution" { value = aws_cloudfront_distribution.shop.id }
output "cluster" { value = aws_ecs_cluster.shop.name }
output "function" { value = aws_lambda_function.report.function_name }
