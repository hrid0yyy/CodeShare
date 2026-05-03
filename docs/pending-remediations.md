# CodeShare — Pending Remediations

This document tracks the few remaining items from the initial code review dated 2026-04-28 that have not yet been fully implemented.

---

## 🟠 Security & Architecture

### 1. Enforce TLS for LAN Traffic
**Original Issue #6:** All traffic (file contents, bearer tokens) is transmitted as plaintext over HTTP.
**Status:** Pending.
**Recommendation:** Implement self-signed certificate generation on first run and switch the protocol to HTTPS. Note that this will require updating the mDNS discovery to broadcast the new scheme.

### 2. Global Upload Size Limit
**Original Issue #8:** `CodeShareController.cs` still uses `[RequestSizeLimit(long.MaxValue)]`.
**Status:** Pending.
**Recommendation:** Replace `long.MaxValue` with a configurable limit (e.g., `524288000` for 500 MB) to prevent Disk/Memory exhaustion Denial of Service.

---

## 🟡 Code Quality & Refactoring

### 3. Duplicated `GetRemoteIp` Helper
**Original Issue #21:** Both `CodeShareController` and `SharesController` define an identical `private string GetRemoteIp()` method.
**Status:** Pending.
**Recommendation:** Move this logic into an `HttpContext` extension method (e.g., `CodeShare.Server.Extensions.HttpContextExtensions`) to centralize the implementation.

### 4. `async void` in WPF Lifecycle
**Original Issue #19:** `App.xaml.cs` still uses `async void` for `OnStartup` and `OnExit`.
**Status:** Partially Addressed (Error handling added).
**Recommendation:** While `async void` is often unavoidable in event handlers, consider refactoring to a bootstrapper that uses `async Task` for the main logic before returning control to the WPF lifecycle.

---

## 🟢 Testing

### 5. Expand Integration Test Coverage
**Original Issue #28:** Core network logic and MCP tools still have low automated test coverage.
**Status:** Ongoing.
**Recommendation:** Add integration tests for `PeerService` and `DiscoveryService` using a mock network interface to verify end-to-end connectivity without requiring actual LAN hardware.
