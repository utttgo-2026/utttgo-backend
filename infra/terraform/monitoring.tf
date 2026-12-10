# =============================================================================
# UTTT-GO observability alerts
# CPU/status metrics are native EC2 metrics. Memory and disk metrics require the
# CloudWatch Agent, which is not installed by the current bootstrap.
# =============================================================================

resource "aws_sns_topic" "alerts" {
  name = "${var.project_name}-${var.environment}-alerts"
}

resource "aws_sns_topic_subscription" "alert_email" {
  topic_arn = aws_sns_topic.alerts.arn
  protocol  = "email"
  endpoint  = var.alert_email
}

resource "aws_cloudwatch_metric_alarm" "ec2_cpu_high" {
  count = var.api_node_count

  alarm_name          = "${var.project_name}-${var.environment}-ec2-cpu-high${count.index == 0 ? "" : "-${count.index + 1}"}"
  alarm_description   = "EC2 CPU utilization is above 80 percent for five minutes."
  comparison_operator = "GreaterThanThreshold"
  evaluation_periods  = 1
  metric_name         = "CPUUtilization"
  namespace           = "AWS/EC2"
  period              = 300
  statistic           = "Average"
  threshold           = 80
  treat_missing_data  = "notBreaching"
  alarm_actions       = [aws_sns_topic.alerts.arn]

  dimensions = {
    InstanceId = aws_instance.api[count.index].id
  }
}

resource "aws_cloudwatch_metric_alarm" "ec2_status_check_failed" {
  count = var.api_node_count

  alarm_name          = "${var.project_name}-${var.environment}-ec2-status-check-failed${count.index == 0 ? "" : "-${count.index + 1}"}"
  alarm_description   = "EC2 instance or system status check failed."
  comparison_operator = "GreaterThanThreshold"
  evaluation_periods  = 1
  metric_name         = "StatusCheckFailed"
  namespace           = "AWS/EC2"
  period              = 60
  statistic           = "Maximum"
  threshold           = 0
  treat_missing_data  = "notBreaching"
  alarm_actions       = [aws_sns_topic.alerts.arn]

  dimensions = {
    InstanceId = aws_instance.api[count.index].id
  }
}

locals {
  api_metric_namespace = "${var.project_name}/${var.environment}/api"
}

resource "aws_cloudwatch_log_metric_filter" "api_5xx" {
  name           = "${var.project_name}-${var.environment}-api-5xx"
  log_group_name = aws_cloudwatch_log_group.app.name
  pattern        = "{ $.statusCode >= 500 }"

  metric_transformation {
    name          = "Api5xxCount"
    namespace     = local.api_metric_namespace
    value         = "1"
    default_value = 0
  }
}

resource "aws_cloudwatch_log_metric_filter" "api_high_latency" {
  name           = "${var.project_name}-${var.environment}-api-high-latency"
  log_group_name = aws_cloudwatch_log_group.app.name
  pattern        = "{ $.elapsedMs >= 1000 }"

  metric_transformation {
    name          = "ApiHighLatencyCount"
    namespace     = local.api_metric_namespace
    value         = "1"
    default_value = 0
  }
}

resource "aws_cloudwatch_log_metric_filter" "fcm_errors" {
  name           = "${var.project_name}-${var.environment}-fcm-errors"
  log_group_name = aws_cloudwatch_log_group.app.name
  pattern        = "{ $.message = \"*FCM*\" }"

  metric_transformation {
    name          = "FcmErrorCount"
    namespace     = local.api_metric_namespace
    value         = "1"
    default_value = 0
  }
}

resource "aws_cloudwatch_log_metric_filter" "redis_mongo_errors" {
  name           = "${var.project_name}-${var.environment}-redis-mongo-errors"
  log_group_name = aws_cloudwatch_log_group.app.name
  pattern        = "{ ($.message = \"*Redis*\") || ($.message = \"*Mongo*\") }"

  metric_transformation {
    name          = "RedisMongoErrorCount"
    namespace     = local.api_metric_namespace
    value         = "1"
    default_value = 0
  }
}

resource "aws_cloudwatch_metric_alarm" "api_5xx" {
  alarm_name          = "${var.project_name}-${var.environment}-api-5xx"
  alarm_description   = "The API log group reported one or more HTTP 5xx responses in five minutes."
  comparison_operator = "GreaterThanThreshold"
  evaluation_periods  = 1
  metric_name         = aws_cloudwatch_log_metric_filter.api_5xx.metric_transformation[0].name
  namespace           = local.api_metric_namespace
  period              = 300
  statistic           = "Sum"
  threshold           = 0
  treat_missing_data  = "notBreaching"
  alarm_actions       = [aws_sns_topic.alerts.arn]
}

resource "aws_cloudwatch_metric_alarm" "api_high_latency" {
  alarm_name          = "${var.project_name}-${var.environment}-api-high-latency"
  alarm_description   = "The API log group reported elapsedMs of at least 1000 milliseconds."
  comparison_operator = "GreaterThanThreshold"
  evaluation_periods  = 1
  metric_name         = aws_cloudwatch_log_metric_filter.api_high_latency.metric_transformation[0].name
  namespace           = local.api_metric_namespace
  period              = 300
  statistic           = "Sum"
  threshold           = 0
  treat_missing_data  = "notBreaching"
  alarm_actions       = [aws_sns_topic.alerts.arn]
}

resource "aws_cloudwatch_metric_alarm" "fcm_errors" {
  alarm_name          = "${var.project_name}-${var.environment}-fcm-errors"
  alarm_description   = "The API log group reported an FCM error."
  comparison_operator = "GreaterThanThreshold"
  evaluation_periods  = 1
  metric_name         = aws_cloudwatch_log_metric_filter.fcm_errors.metric_transformation[0].name
  namespace           = local.api_metric_namespace
  period              = 300
  statistic           = "Sum"
  threshold           = 0
  treat_missing_data  = "notBreaching"
  alarm_actions       = [aws_sns_topic.alerts.arn]
}

resource "aws_cloudwatch_metric_alarm" "redis_mongo_errors" {
  alarm_name          = "${var.project_name}-${var.environment}-redis-mongo-errors"
  alarm_description   = "The API log group reported a Redis or MongoDB error."
  comparison_operator = "GreaterThanThreshold"
  evaluation_periods  = 1
  metric_name         = aws_cloudwatch_log_metric_filter.redis_mongo_errors.metric_transformation[0].name
  namespace           = local.api_metric_namespace
  period              = 300
  statistic           = "Sum"
  threshold           = 0
  treat_missing_data  = "notBreaching"
  alarm_actions       = [aws_sns_topic.alerts.arn]
}
