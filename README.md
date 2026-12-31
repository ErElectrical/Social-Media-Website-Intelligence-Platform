# SocialWebIntelligence

**A modular, .NET-based intelligence platform for website monitoring, competitor price tracking, and social media data collection.**

SocialWebIntelligence is an evolving software platform designed to collect, organize, monitor, and analyze publicly accessible information from websites and social media sources.

The project is built using **C#, ASP.NET Core, .NET 9, Entity Framework Core, and MariaDB**, with a modular architecture intended to support multiple intelligence capabilities within a shared application.

Rather than building separate tools for each use case, the goal is to develop a common platform with independent modules that can evolve and expand over time.

> **Project status:** Active development. This repository contains implemented functionality, experimental collectors, and planned capabilities. It is a development and portfolio project, not a claim of production-ready SaaS deployment.

---

## Table of Contents

- [Project Overview](#project-overview)
- [Platform Modules](#platform-modules)
  - [Website Intelligence](#1-website-intelligence)
  - [Competitor Price Intelligence](#2-competitor-price-intelligence)
  - [Social Media Intelligence](#3-social-media-intelligence)
- [Architecture](#architecture)
- [Technology Stack](#technology-stack)
- [Data Collection Approach](#data-collection-approach)
- [Project Structure](#project-structure)
- [Getting Started](#getting-started)
- [Configuration](#configuration)
- [Running the Application](#running-the-application)
- [Testing](#testing)
- [Security and Responsible Collection](#security-and-responsible-collection)
- [Current Limitations](#current-limitations)
- [Roadmap](#roadmap)

---

## Project Overview

The platform is being developed around three primary intelligence capabilities:

| Module | Purpose |
|---|---|
| Website Intelligence | Monitor websites, discover relevant pages, extract business information, and identify content changes. |
| Competitor Price Intelligence | Monitor competitor products, collect pricing information, and maintain historical price observations. |
| Social Media Intelligence | Register social media accounts and develop platform-specific data collection capabilities. |

The long-term objective is to provide a common platform for monitoring different information sources while keeping each intelligence module independently maintainable.

### Core design objectives

- Modular architecture with separate intelligence modules.
- Shared authentication and role-based access.
- Multi-tenant data separation.
- Reusable collection and persistence services.
- Automated background collection.
- Historical data storage and change tracking.
- Extensible collectors for different websites and platforms.

---

## Platform Modules

### 1. Website Intelligence

**Purpose:** Collect and monitor publicly accessible information from registered websites.

Implemented capabilities include:

- Register and manage monitored websites.
- Discover relevant pages such as Contact, About, News, and General pages.
- Extract website content using HTML parsing.
- Use HTTP-based collection with Playwright fallback for browser-rendered content.
- Support browser-based collection through Chrome DevTools Protocol (CDP).
- Store extracted information as structured collection records.
- Maintain historical website collection snapshots.
- Detect changes between successive collections.
- Track collection attempts, response status, final URL, response time, and accessibility information.
- Persist website collection results in MariaDB.

**Collection approach**

The module uses different collection strategies depending on the website:

1. HTTP requests for ordinary HTML pages.
2. HTML parsing using HtmlAgilityPack.
3. Playwright for pages requiring browser rendering.
4. CDP-based browser collection where an existing Chrome session is required.

The collection architecture is designed to allow additional extraction strategies without coupling them to the MVC interface.

### 2. Competitor Price Intelligence

**Purpose:** Collect competitor product information and maintain historical pricing data.

Implemented development capabilities include:

- Register competitors.
- Register competitor websites.
- Associate products with competitor websites.
- Extract product information from registered product URLs.
- Parse structured product data from JSON-LD and metadata where available.
- Support configurable site-specific extraction logic.
- Store extracted product information.
- Persist historical price observations.
- Maintain collection attempt information.
- Execute competitor price collection through the background Worker.

The extraction approach currently supports structured product information and selected HTML-based extraction strategies.

**Important:** Product extraction reliability depends on the target website. Some e-commerce websites restrict automated requests or return HTTP 403 and 429 responses. The platform records collection attempts, but successful extraction is not guaranteed for every website.

**Planned extensions:**

- Product matching across competitors.
- Price comparison dashboards.
- Price-change alerts.
- Availability and stock monitoring.
- Improved extraction diagnostics and recovery strategies.

### 3. Social Media Intelligence

**Purpose:** Build a common account-management foundation with platform-specific social media collectors.

Implemented development capabilities include:

- Social media account registration.
- Support for classifying registered accounts as Own or Competitor.
- Account details and management interface.
- Tenant-aware account access.
- Initial YouTube browser-based collection workflow.
- YouTube page inspection using Playwright and Chrome DevTools Protocol.

**Current YouTube implementation**

The initial YouTube collector connects to an existing Chrome instance through CDP and uses Playwright to inspect a rendered channel page.

It currently captures:

- Page title.
- Final page URL.
- Visible page text.
- Rendered HTML.
- HTTP response status.

This is an initial browser extraction capability. Structured channel information, historical channel records, and complete platform-specific analytics are still under development.

**Future extensions:**

- Structured YouTube channel information extraction.
- Channel and video monitoring.
- Historical social media data.
- Additional platform-specific collectors.
- Official API integrations where access and permissions are available.

---

## Architecture

The solution follows a layered architecture that separates the application interface, domain models, infrastructure operations, and background processing.

### Architectural responsibilities

| Layer | Responsibility |
|---|---|
| Web | ASP.NET Core MVC interface, controllers, authentication, and application workflows. |
| Core | Shared domain entities and data-transfer objects. |
| Infrastructure | Data access, collection services, extractors, persistence, and external integrations. |
| Worker | Scheduled background collection and processing. |
| Tests | Automated tests for application components and collection logic. |

### Architecture principles

**Separation of concerns**

Controllers handle application requests and coordinate services. Collection and extraction logic remain outside the MVC controllers.

**Modular collectors**

Website, competitor price, and social media collectors are organized independently so that platform-specific logic does not unnecessarily affect other modules.

**Dependency injection**

Services are registered through ASP.NET Core dependency injection, allowing implementations to be replaced or extended without tightly coupling application components.

**Multi-tenant foundation**

The application supports client-based data ownership and role-based access.

The intended roles include:

- PlatformAdmin
- ClientAdmin
- ClientViewer

Client-facing operations apply tenant filtering so that users are restricted to their own client's data, while PlatformAdmin operations can access cross-client data where authorized.

**Background processing**

The Worker project runs scheduled collection cycles independently of normal MVC requests.

The collection interval is configurable through:

`Worker:CollectionIntervalMinutes`

The default interval in the current Worker implementation is 360 minutes.

---

## Technology Stack

| Technology | Usage |
|---|---|
| C# | Primary programming language |
| .NET 9 | Application framework |
| ASP.NET Core MVC | Web application |
| Entity Framework Core | ORM and database access |
| MariaDB | Relational database |
| Pomelo.EntityFrameworkCore.MySql | MariaDB/MySQL EF Core provider |
| Microsoft.AspNetCore.Identity | Authentication and role management |
| HtmlAgilityPack | HTML parsing |
| Microsoft.Playwright | Browser automation and rendered-page collection |
| Chrome DevTools Protocol | Connection to an existing Chrome browser |
| xUnit | Automated testing |

The application is primarily implemented in C# and .NET. Python is used only where appropriate for local development and testing utilities.

---

## Data Collection
