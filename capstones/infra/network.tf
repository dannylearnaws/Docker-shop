resource "aws_vpc" "caps" {
  cidr_block           = "10.0.0.0/16"
  enable_dns_hostnames = true
  tags                 = { Name = "docker-shop-caps" }
}

resource "aws_subnet" "public" {
  count                   = 2
  vpc_id                  = aws_vpc.caps.id
  cidr_block              = "10.0.${count.index}.0/24"
  availability_zone       = data.aws_availability_zones.all.names[count.index]
  map_public_ip_on_launch = true
  tags                    = { Name = "docker-shop-caps-public-${count.index}" }
}

resource "aws_internet_gateway" "caps" { vpc_id = aws_vpc.caps.id }

resource "aws_route_table" "public" {
  vpc_id = aws_vpc.caps.id
  route {
    cidr_block = "0.0.0.0/0"
    gateway_id = aws_internet_gateway.caps.id
  }
}

resource "aws_route_table_association" "public" {
  count          = 2
  subnet_id      = aws_subnet.public[count.index].id
  route_table_id = aws_route_table.public.id
}

# Two doors, each one opens only for the door before it.
data "aws_ec2_managed_prefix_list" "cloudfront" { name = "com.amazonaws.global.cloudfront.origin-facing" }

resource "aws_security_group" "balancer" {
  name   = "docker-shop-caps-balancer"
  vpc_id = aws_vpc.caps.id
  ingress {
    description     = "Only from CloudFront"
    from_port       = 8001
    to_port         = 8005
    protocol        = "tcp"
    prefix_list_ids = [data.aws_ec2_managed_prefix_list.cloudfront.id]
  }
  egress {
    from_port   = 0
    to_port     = 0
    protocol    = "-1"
    cidr_blocks = ["0.0.0.0/0"]
  }
}

resource "aws_security_group" "app" {
  name   = "docker-shop-caps-app"
  vpc_id = aws_vpc.caps.id
  ingress {
    description     = "Only from the load balancer"
    from_port       = 8080
    to_port         = 8080
    protocol        = "tcp"
    security_groups = [aws_security_group.balancer.id]
  }
  egress {
    from_port   = 0
    to_port     = 0
    protocol    = "-1"
    cidr_blocks = ["0.0.0.0/0"]
  }
}
