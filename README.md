# Wire

**Lightweight, role-based reference resolution for Unity.**

Wire connects independent GameObjects and prefabs without hardcoded scene references, singleton managers, or external dependencies.

One GameObject publishes a reference. Another requests it. Wire connects them through a shared Role.

> Wire discovers references. Your gameplay code makes decisions.

---

## Features

- Pure Unity implementation
- No external dependencies
- No required scene initialization
- Inspector-based configuration
- Runtime registration and removal
- Automatic support for spawned and destroyed providers
- Cross-scene reference resolution
- Layer-based context isolation
- Interface and concrete component support
- Single-provider and multiple-provider resolution
- Explicit resolution states
- Reusable, allocation-conscious resolution APIs
- Custom Unity inspectors
- Wire Monitor
- Scene View connection visualization
- Hierarchy indicators
- Scene and project auditing

## Table of Contents

- [Installation](#installation)
- [Core Concepts](#core-concepts)
- [Quick Start](#quick-start)
- [When to Use Wire](#when-to-use-wire)
- [Resolution API](#resolution-api)
- [Resolution States](#resolution-states)
- [Layers](#layers)
- [Runtime Configuration](#runtime-configuration)
- [Working with Interfaces](#working-with-interfaces)
- [Input and Output Architecture](#input-and-output-architecture)
- [Code-Based Connections](#code-based-connections)
- [Object Lifecycle](#object-lifecycle)
- [Editor Tools](#editor-tools)
- [Performance](#performance)
- [Troubleshooting](#troubleshooting)
- [Project Structure](#project-structure)
- [Design Principles](#design-principles)
- [API Reference](#api-reference)

---

## Installation

Copy the `Assets/FeatureWiring` directory into your Unity project.
```text
Assets/
└── FeatureWiring/
├── Runtime/
│   ├── Wire.cs
│   ├── WireRole.cs
│   ├── WireLink.cs
│   ├── WireExport.cs
│   ├── WireScope.cs
│   └── IWireMember.cs
│
└── Editor/
├── WireLinkEditor.cs
├── WireExportEditor.cs
├── WireRoleEditor.cs
├── WireMonitorWindow.cs
├── WireSceneViewOverlay.cs
├── WireHierarchyIcons.cs
├── WireAudit.cs
├── WireEditorGUI.cs
└── WireEditorData.cs
