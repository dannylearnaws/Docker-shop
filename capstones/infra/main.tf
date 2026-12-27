terraform {
  required_version = ">= 1.10"
  required_providers {
    aws    = { source = "hashicorp/aws", version = "~> 6.0" }
    random = { source = "hashicorp/random", version = "~> 3.0" }
  }
  backend "s3" {
    key          = "capstones.tfstate"
    region       = "eu-north-1"
    use_lockfile = true
  }
}

provider "aws" {
  region = "eu-north-1"
  default_tags { tags = { Project = "docker-shop" } }
}

variable "tag" {
  description = "Which image to run: the number of the commit"
  type        = string
}

variable "copies" {
  description = "1 is on, 0 is off"
  type        = number
  default     = 1
}

data "aws_availability_zones" "all" { state = "available" }
data "aws_region" "here" {}
data "aws_caller_identity" "me" {}

# No role of the capstones can ever do more than this policy allows.
locals { boundary = "arn:aws:iam::${data.aws_caller_identity.me.account_id}:policy/docker-shop-caps-boundary" }

output "websites" { value = { for name, d in aws_cloudfront_distribution.app : name => "https://${d.domain_name}" } }
