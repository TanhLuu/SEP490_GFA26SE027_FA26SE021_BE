namespace BizConnect.Notification.Domain.Enums;

public enum CatalogStatus { ACTIVE, INACTIVE }
public enum NotificationChannel { IN_APP, EMAIL, PUSH }
public enum RecipientStatus { UNREAD, READ, ARCHIVED }
public enum DevicePlatform { ANDROID, IOS, WEB }
public enum DeviceTokenStatus { ACTIVE, INVALID, REVOKED }
public enum SmtpSecurityMode { NONE, SSL_TLS, STARTTLS }
public enum EmailAuthType { NONE, USER_PASSWORD, APP_PASSWORD, OAUTH2 }
public enum DeliveryStatus { PENDING, SENT, DELIVERED, FAILED, BOUNCED }
public enum ScheduleStatus { SCHEDULED, TRIGGERED, CANCELLED }
public enum InboxStatus { PENDING, PROCESSED, FAILED }
public enum OutboxStatus { PENDING, PUBLISHED, FAILED }
