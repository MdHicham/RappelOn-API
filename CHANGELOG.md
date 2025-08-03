# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added
- Initial release of Rappelon API
- Email monitoring and processing system
- Gmail integration with IMAP/SMTP
- Automatic email labeling (Urgent/Offers)
- Email reminder system
- REST API endpoints for email processing
- Configuration management via API
- Swagger documentation
- CORS support for frontend integration

### Features
- **EmailProcessor**: Core service for Gmail interaction
- **EmailController**: API endpoint for triggering email processing
- **ConfigController**: Configuration management endpoints
- **Smart Keyword Detection**: Configurable keywords for email categorization
- **Automatic Labeling**: Creates Gmail labels for categorized emails
- **Reminder Emails**: Sends formatted reminder emails for unread important emails
- **Security**: Uses Gmail App Passwords for authentication

### Security
- Sensitive configuration excluded from Git
- Example configuration provided
- App Password authentication support

## [1.0.0] - 2025-08-03

### Added
- Initial project setup
- Complete email processing workflow
- API documentation
- Git repository initialization
