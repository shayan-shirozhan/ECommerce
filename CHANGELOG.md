# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

> This first tracked changelog describes the current marketplace MVP baseline proposed for `v1.0.0`. When the release is published, move these entries into `## [1.0.0] - YYYY-MM-DD` and start a fresh Unreleased section.

### Added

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

- HttpOnly refresh-token cookie handling with rotation, replay detection, and token-family revocation.
- Origin validation for browser authentication flows, write-request rate limiting, and defensive HTTP response headers.
- Production configuration validation, host restrictions, HSTS, and guidance for durable ASP.NET Core Data Protection keys and trusted reverse-proxy headers.

### Changed

- Documented local Development, public Demo, payment operations, production-readiness considerations, and the five-minute API demonstration workflow.

[Unreleased]: https://github.com/shayan-shirozhan/ECommerce/compare/v1.0.0...HEAD
