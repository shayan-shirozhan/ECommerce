# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.0] - 2026-11-29

### Added

- Product image uploads for JPEG, PNG, and WebP files, with content-signature validation, a 5 MiB limit, local file storage, public URLs, and persistent Docker storage.
- Customer email confirmation with a dedicated 24-hour Identity token provider, confirmation/resend endpoints, and verified-email login enforcement.
- A data migration that preserves access for accounts existing before email confirmation became mandatory.
- Multi-vendor marketplace API built with .NET 10, ASP.NET Core, PostgreSQL, and Entity Framework Core, organized into Domain, Application, Infrastructure, and API projects.
- CQRS use cases with MediatR and FluentValidation, including request validation and centralized application behavior.
- Customer identity and account workflows: registration/login, JWT access tokens, refresh-token rotation and replay detection, profile and password management, password reset, and shipping addresses.
- Product catalog capabilities for brands, categories, products, variants, and seller offers, with customer cart and wishlist workflows.
- Multi-vendor checkout that creates one customer order with seller-specific order groups and reserves inventory during order creation.
- Order cancellation/expiration and seller-specific fulfillment workflows, including shipment tracking.
- Payment integrations and lifecycle handling for ZarinPal initiation and verification, callback processing, background reconciliation, and audited administrator resolution of ambiguous payments.
- Development and isolated Demo payment flows, with deterministic mock-payment endpoints kept separate from real provider integration.
- SMTP password-reset email delivery through MailKit and a local Mailpit inbox for development.
- Operational endpoints, OpenAPI/Scalar documentation, Docker Compose environments, and deployment guidance for the isolated public Demo.
- Automated NUnit coverage including PostgreSQL integration tests with Testcontainers and API end-to-end tests with `WebApplicationFactory`.
- GitHub Actions quality gates for Release build, tests, changed-file formatting, Cobertura line/branch coverage, Docker runtime smoke tests, and Demo Compose validation.
- README screenshots, an illustrative multi-vendor purchase-flow animation, and a Codecov coverage badge/upload integration.

### Security

- Prevent unconfirmed customers from obtaining access and refresh tokens; return a generic response from the resend endpoint to avoid account enumeration.
- Require TLS-enabled SMTP and an HTTPS confirmation landing page for normal non-Development API startup.
- HttpOnly refresh-token cookie handling with rotation, replay detection, and token-family revocation.
- Origin validation for browser authentication flows, write-request rate limiting, and defensive HTTP response headers.
- Production configuration validation, host restrictions, HSTS, and guidance for durable ASP.NET Core Data Protection keys and trusted reverse-proxy headers.

### Changed

- Documented product image storage, email confirmation, local Development, public Demo, payment operations, production-readiness considerations, and the five-minute API demonstration workflow.

[Unreleased]: https://github.com/shayan-shirozhan/ECommerce/compare/v1.0.0...HEAD
[1.0.0]: https://github.com/shayan-shirozhan/ECommerce/releases/tag/v1.0.0
