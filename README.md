# Wire

**Role-based references, requests, and events for Unity.**

> **Wire Preview** — This README accompanies `Wire-Preview.zip`. Compilation in Unity and Play Mode behavior have not yet been verified.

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
- [Events and Observations](#events-and-observations)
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

Extract `Wire-Preview.zip` into your Unity project root so the package lands at `Assets/Wire/`. If upgrading from the old `Assets/FeatureWiring/` folder, back up your project, remove the old copy, update namespace imports to `using Wire;`, and check serialized references.

```text
Assets/
└── Wire/
    ├── Runtime/
    │   ├── Channels/
    │   ├── Listeners/
    │   ├── WireIO.cs
    │   ├── WireEvents.cs
    │   ├── WireEvent.cs
    │   ├── WireEventPump.cs
    │   ├── WireSubscription.cs
    │   ├── WireListener.cs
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
```

Import the namespace into your scripts:

```csharp
using Wire;
```

No additional scene objects or initialization scripts are required.

### Requirements

- Unity with support for the APIs used by the package.
- Main-thread access.
- No third-party dependencies.

The current editor implementation uses Unity's newer `EntityId`
and hierarchy callback APIs. Older Unity versions may require
compatibility changes.

---

## Core Concepts

Wire consists of four primary concepts.

| Concept | Responsibility |
|---|---|
| `WireRole` | Identifies a connection. |
| `WireExport` | Publishes a component. |
| `WireLink` | Requests a component. |
| `Layer` | Separates independent contexts. |

### Architecture

```mermaid
flowchart LR
    A[Provider GameObject] --> B[WireExport]
    B --> C[Wire Registry]
    D[Consumer GameObject] --> E[WireLink]
    E --> C
    F[WireRole Asset] -.-> B
    F -.-> E
```

The provider does not need to know who consumes its reference.

The consumer does not need to know where the provider exists.

Both agree on a shared Role and compatible component type.

### WireRole

A `WireRole` is a ScriptableObject asset representing the identity
of a connection.

Example Roles:

```text
CameraTarget.asset
PlayerHealth.asset
EquippedWeapon.asset
AudioService.asset
Enemy.asset
```

Create a Role using:

**Assets → Create → Wire → Role**

> Both sides must reference the same asset. Two different assets
> with identical names are not the same Role.

### WireExport

A component that publishes another component.

| Field | Description |
|---|---|
| Role | The identity under which the component is published. |
| Source | The actual component being published. |
| Layer | The context in which it is available. |

### WireLink

A component that requests an exported reference.

| Field | Description |
|---|---|
| Role | The identity being requested. |
| Layer | The context from which providers are visible. |

---

## Quick Start

### Example: Camera follows Player

This example connects a camera to a player without assigning
the player directly to the camera.

### 1. Create a Role

Create a new Wire Role asset named `CameraTarget`.

```text
Assets/
└── WireRoles/
    └── CameraTarget.asset
```

### 2. Configure the Player

Add a `WireExport` component to the Player GameObject.

```text
Player
├── Transform
├── PlayerMovement
└── WireExport
    ├── Role: CameraTarget
    ├── Source: Player Transform
    └── Layer: 0
```

Assign the player's Transform component to the Source field.

### 3. Configure the Camera

Add a `WireLink` component to the camera.

```text
Main Camera
├── Transform
├── Camera
└── WireLink
    ├── Role: CameraTarget
    └── Layer: 0
```

Assign the same `CameraTarget` asset.

### 4. Create CameraFollow.cs

```csharp
using UnityEngine;
using Wire;

public sealed class CameraFollow : MonoBehaviour
{
    [SerializeField] private WireLink targetLink;

    [SerializeField]
    private Vector3 offset = new Vector3(0f, 5f, -8f);

    private void LateUpdate()
    {
        if (!targetLink.TryGet<Transform>(out var target))
            return;

        transform.position = target.position + offset;

        transform.LookAt(target);
    }
}
```

Attach the script to the camera.

Assign the camera's local WireLink to the `Target Link` field.

### 5. Enter Play Mode

Move the player around.

The camera should follow the player.

Try disabling, destroying, and replacing the player with another
provider using the same Role.

The camera can resolve the replacement without requiring a new
serialized reference.

---

## When to Use Wire

Wire is intended for external references, not as a replacement
for Unity's existing reference mechanisms.

| Situation | Recommended Approach |
|---|---|
| Same GameObject | `GetComponent<T>()` |
| Parent component | `GetComponentInParent<T>()` |
| Child component | `GetComponentInChildren<T>()` |
| Known prefab reference | `[SerializeField]` |
| Known scene reference | `[SerializeField]` |
| Dynamically spawned external object | Wire |
| Independent prefab | Wire |
| Cross-scene dependency | Wire |
| Shared scene service | Wire |
| Independent player contexts | Wire Layers |

### Local References

```csharp
private void Awake()
{
    body = GetComponent<Rigidbody>();

    animator = GetComponentInChildren<Animator>();
}
```

### External References

```csharp
if (inventoryLink.TryGet<InventoryService>(out var inventory))
{
    // Use the external inventory service.
}
```

> Unity handles local references. Wire handles external references.

---

## Resolution API

WireLink provides three primary methods.

| Method | Purpose |
|---|---|
| `TryGet<T>()` | Request one usable provider. |
| `Resolve<T>()` | Request one provider with diagnostic information. |
| `CopyTo<T>()` | Collect all usable matching providers. |

### TryGet

Use `TryGet` for ordinary gameplay requests.

```csharp
if (!healthLink.TryGet<PlayerHealth>(out var health))
    return;

Debug.Log(health.CurrentHealth);
```

`TryGet` returns true only when resolution produces one usable
provider.

It does not arbitrarily select between multiple matching providers.

### Resolve

Use `Resolve` when the reason for a failure matters.

```csharp
WireState state =
    healthLink.Resolve<PlayerHealth>(out var health);

switch (state)
{
    case WireState.Ready:
        Debug.Log(health.CurrentHealth);
        break;

    case WireState.Missing:
        Debug.LogWarning("No matching provider.");
        break;

    case WireState.Inactive:
        Debug.LogWarning("The connection is inactive.");
        break;

    case WireState.Ambiguous:
        Debug.LogWarning("Multiple providers match.");
        break;

    case WireState.Closed:
        Debug.LogWarning("The scope is closed.");
        break;
}
```

### CopyTo

Use `CopyTo` when multiple providers are expected.

```csharp
using System.Collections.Generic;
using UnityEngine;
using Wire;

public sealed class EnemyScanner : MonoBehaviour
{
    [SerializeField] private WireLink enemiesLink;

    private readonly List<Enemy> enemies =
        new List<Enemy>(32);

    public void Scan()
    {
        int count = enemiesLink.CopyTo(enemies);

        for (int i = 0; i < count; i++)
        {
            Debug.Log(enemies[i].name);
        }
    }
}
```

`CopyTo` clears the destination list before filling it.

Reuse the list to avoid repeated collection allocations.

Do not depend on provider iteration order.

### Target Selection

Wire discovers available providers.

Your gameplay code determines which provider to use.

```csharp
public Enemy FindNearest()
{
    enemiesLink.CopyTo(enemies);

    Enemy nearest = null;
    float bestDistance = float.PositiveInfinity;

    for (int i = 0; i < enemies.Count; i++)
    {
        Enemy enemy = enemies[i];

        float distance =
            (enemy.transform.position -
             transform.position).sqrMagnitude;

        if (distance >= bestDistance)
            continue;

        bestDistance = distance;
        nearest = enemy;
    }

    return nearest;
}
```

Wire does not implement target selection rules.

---

## Resolution States

```csharp
public enum WireState
{
    Missing,
    Inactive,
    Ambiguous,
    Closed,
    Ready
}
```

| State | Meaning |
|---|---|
| `Missing` | No matching provider is available. |
| `Inactive` | The link or matching source is inactive. |
| `Ambiguous` | Multiple providers match a single-provider request. |
| `Closed` | The selected scope has been closed. |
| `Ready` | Exactly one usable provider was resolved. |

### Matching Behavior

Wire evaluates matching providers before deciding whether a
matching source is active.

If multiple registered providers match, Wire does not silently
select one because another matching source is inactive.

This prevents accidental provider selection.

Disabling a WireExport removes its registration, which may result
in `Missing` rather than `Inactive`.

---

## Layers

Layers isolate independent contexts while allowing shared services.

Wire Layers are independent of Unity Physics Layers.

### Rules

- Layer `0` is global.
- A link on layer `0` sees exports on every layer.
- A positive layer sees its own layer and global exports.
- Different positive layers are isolated.
- Negative layers are invalid.
- Matching layers do not receive priority over global exports.

### Visibility Matrix

| Link Layer | Export 0 | Export 1 | Export 2 | Export 3 |
|---|:---:|:---:|:---:|:---:|
| 0 | Yes | Yes | Yes | Yes |
| 1 | Yes | Yes | No | No |
| 2 | Yes | No | Yes | No |
| 3 | Yes | No | No | Yes |

### Split-Screen Example

```mermaid
flowchart TB
    subgraph Global["Global — Layer 0"]
        Audio[AudioService]
    end

    subgraph P1["Layer 1"]
        Camera1[Camera 1] --> Player1[Player 1]
    end

    subgraph P2["Layer 2"]
        Camera2[Camera 2] --> Player2[Player 2]
    end

    Player1 --> Audio
    Player2 --> Audio
```

Configure the objects as follows:

| Object | Component | Role | Layer |
|---|---|---|---:|
| Player 1 | WireExport | CameraTarget | 1 |
| Camera 1 | WireLink | CameraTarget | 1 |
| Player 2 | WireExport | CameraTarget | 2 |
| Camera 2 | WireLink | CameraTarget | 2 |
| AudioService | WireExport | GameAudio | 0 |

Both players can access the global audio service.

Each camera sees its corresponding player.

### Global Is Not Fallback

Consider the following configuration:

```text
Audio A → Role: Audio, Layer: 0
Audio B → Role: Audio, Layer: 1

Link    → Role: Audio, Layer: 1
```

Both providers match.

The result is:

```text
Ambiguous
```

Wire does not automatically prioritize local providers.

Implement fallback behavior explicitly if required.

---

## Runtime Configuration

Change a link's layer:

```csharp
link.SetLayer(1);
```

Change an export's layer:

```csharp
export.SetLayer(1);
```

### Configuring Reusable Prefabs

The following optional helper assigns a context to selected
Wire components within a prefab.

```csharp
using UnityEngine;
using Wire;

public sealed class WireLayerSetup : MonoBehaviour
{
    [SerializeField] private WireLink[] links;
    [SerializeField] private WireExport[] exports;

    public void Configure(int layer)
    {
        for (int i = 0; i < links.Length; i++)
        {
            links[i].SetLayer(layer);
        }

        for (int i = 0; i < exports.Length; i++)
        {
            exports[i].SetLayer(layer);
        }
    }
}
```

Assign the relevant links and exports through the Inspector.

### Spawning Players

```csharp
using UnityEngine;

public sealed class PlayerSpawner : MonoBehaviour
{
    [SerializeField] private WireLayerSetup playerPrefab;

    public void SpawnPlayer(int layer)
    {
        WireLayerSetup player = Instantiate(playerPrefab);

        player.Configure(layer);

        player.gameObject.SetActive(true);
    }
}
```

```csharp
SpawnPlayer(1);
SpawnPlayer(2);
SpawnPlayer(3);
```

> Keep the prefab root inactive before instantiation if it must
> never register under its original layer. Configure the instance
> before activating it.

---

## Working with Interfaces

Wire supports concrete components and interfaces.

Interfaces are optional and should be introduced when they provide
a useful boundary.

### Example: Read-Only Health

```csharp
public interface IHealthOutput
{
    int CurrentHealth { get; }

    int MaximumHealth { get; }

    bool IsAlive { get; }
}
```

### Provider

```csharp
using UnityEngine;

public sealed class PlayerHealth :
    MonoBehaviour,
    IHealthOutput
{
    [SerializeField] private int maximumHealth = 100;

    public int CurrentHealth { get; private set; }

    public int MaximumHealth => maximumHealth;

    public bool IsAlive => CurrentHealth > 0;

    private void Awake()
    {
        CurrentHealth = maximumHealth;
    }

    public void ApplyDamage(int amount)
    {
        if (amount <= 0)
            return;

        CurrentHealth =
            Mathf.Max(0, CurrentHealth - amount);
    }

    public void Heal(int amount)
    {
        if (amount <= 0)
            return;

        CurrentHealth =
            Mathf.Min(maximumHealth, CurrentHealth + amount);
    }
}
```

Configure the provider:

```text
Player
├── PlayerHealth
└── WireExport
    ├── Role: PlayerHealth
    ├── Source: PlayerHealth
    └── Layer: 0
```

### Consumer

```csharp
using UnityEngine;
using UnityEngine.UI;
using Wire;

public sealed class HealthBar : MonoBehaviour
{
    [SerializeField] private WireLink healthLink;
    [SerializeField] private Image fill;

    private void Update()
    {
        if (!healthLink.TryGet<IHealthOutput>(out var health))
        {
            fill.fillAmount = 0f;
            return;
        }

        fill.fillAmount = health.MaximumHealth > 0
            ? (float)health.CurrentHealth / health.MaximumHealth
            : 0f;
    }
}
```

This UI example uses Unity UI with a Filled Image.

The health bar can observe health without depending on the
provider's mutation methods.

The health feature itself contains no Wire dependency.

---

## Input and Output Architecture

Wire works with explicit Input and Output contracts.

- **Input:** What can another feature request?
- **Output:** What can another feature observe?
- **Wire:** How does the consumer obtain the reference?

Wire does not enforce gameplay contracts.

### Weapon Example

```mermaid
flowchart LR
    A[Fire Driver] -->|IWeaponInput| B[Weapon]
    B -->|IWeaponOutput| C[Ammo Display]
```

### Input Contract

```csharp
public interface IWeaponInput
{
    bool TryFire();
}
```

### Output Contract

```csharp
public interface IWeaponOutput
{
    int Ammo { get; }

    bool CanFire { get; }
}
```

### Weapon Implementation

```csharp
using UnityEngine;

public sealed class Weapon :
    MonoBehaviour,
    IWeaponInput,
    IWeaponOutput
{
    [SerializeField] private int ammo = 10;

    public int Ammo => ammo;

    public bool CanFire => ammo > 0;

    public bool TryFire()
    {
        if (!CanFire)
            return false;

        ammo--;

        return true;
    }
}
```

Publish the Weapon component:

```text
Weapon
├── Weapon
└── WireExport
    ├── Role: EquippedWeapon
    ├── Source: Weapon
    └── Layer: 1
```

### Requesting an Action

```csharp
using UnityEngine;
using Wire;

public sealed class FireDriver : MonoBehaviour
{
    [SerializeField] private WireLink weaponLink;

    public void OnFireRequested()
    {
        if (!weaponLink.TryGet<IWeaponInput>(out var weapon))
            return;

        bool accepted = weapon.TryFire();

        if (!accepted)
        {
            Debug.Log("Weapon rejected the request.");
        }
    }
}
```

### Reading State

```csharp
using UnityEngine;
using Wire;

public sealed class AmmoDisplay : MonoBehaviour
{
    [SerializeField] private WireLink weaponLink;

    public int DisplayedAmmo { get; private set; }

    private void Update()
    {
        if (!weaponLink.TryGet<IWeaponOutput>(out var weapon))
        {
            DisplayedAmmo = 0;
            return;
        }

        DisplayedAmmo = weapon.Ammo;
    }
}
```

Configure both links with the `EquippedWeapon` Role and layer `1`.

### Connection Failure vs Gameplay Rejection

These are different outcomes.

```csharp
if (!weaponLink.TryGet<IWeaponInput>(out var weapon))
    return;
```

The request was not delivered because no usable connection existed.

```csharp
bool accepted = weapon.TryFire();
```

The request was delivered, and the weapon decided whether to accept it.

Wire resolves the connection.

The feature owns the decision.

---

### Built-in input and output helpers

For a standard request or snapshot, implement `IInput<TRequest, TResult>.Send` or `IOutput<T>.Read`. With `using Wire;`, a `WireLink` exposes these extension methods:

```csharp
if (link.TryRead(out int ammo)) Debug.Log(ammo);
if (link.TrySend(1, out bool accepted)) Debug.Log(accepted);
```

`TrySend` returns `false` if the request was not delivered. A delivered request can still return `accepted == false`. The custom weapon interfaces above use `TryGet` instead.

## Events and Observations

Use `Subscribe` for occurrences such as a shot fired. Use `Observe` for state such as remaining ammo, so a newly enabled display can render immediately.

| WireLink method | Callback behavior |
| --- | --- |
| `Subscribe<T>` | Receives future `Raised` events from one ready `IEvent<T>`. |
| `SubscribeAll<T>` | Receives future events from all matching active providers. |
| `Observe<T>` | Calls `Read()` when an `IObservableOutput<T>` connects or reconnects, then forwards `Raised` values. |
| `Watch<T>` | Reports the initial `WireState` and reference, then changes to either. It does not watch fields on the provider. |

### Example: ammo display

Save these components in separate files. Put `AmmoStore` on the weapon and publish it as the source of a `WireExport`.

```csharp
using System;
using UnityEngine;
using Wire;

public sealed class AmmoStore : MonoBehaviour, IObservableOutput<int>
{
    [SerializeField] private int ammo = 10;
    public event Action<int> Raised;
    public int Read() => ammo;

    public void SpendOne()
    {
        if (ammo <= 0) return;
        ammo--;
        Raised?.Invoke(ammo);
    }
}
```

On the HUD, assign a `WireLink` with the same role and layer to `source`.

```csharp
using System;
using UnityEngine;
using Wire;

public sealed class AmmoObserver : MonoBehaviour
{
    [SerializeField] private WireLink source;
    private IDisposable subscription;

    private void OnEnable() => subscription = source.Observe<int>(Show);
    private void Show(int ammo) => Debug.Log($"Ammo: {ammo}", this);

    private void OnDisable()
    {
        subscription?.Dispose();
        subscription = null;
    }
}
```

With the default value, the display logs `10` on connection and `9` after the first `SpendOne()`. If the provider disappears, `Observe` does not emit a placeholder. Use `Watch<IObservableOutput<int>>` to hide the display when the state is not `Ready`.

Subscriptions return `IDisposable`. Keep the handle and dispose it when the consumer stops listening. `Observe` and `Watch` can call back before the method returns. Wire rechecks bindings in Play Mode using a hidden update component. Events raised while disconnected are not replayed.

### Inspector listeners and channels

To replace the display script with a UnityEvent, add `WireIntListener`, set **Mode** to **Observe**, assign the link, and connect **On Received** to a method taking a dynamic `int`.

For a shared signal without provider lookup:

1. Create a channel via **Assets → Create → Wire → Events → Int**.
2. Assign the asset to a serialized `WireIntEvent` field on the sender and call `channel.Raise(42)`.
3. Set a `WireIntListener` to **Channel**, assign the same asset, and configure **On Received**. In code, use `channel.Subscribe(HandleValue)` and dispose the returned handle.

A channel is a separate asset, not a `WireRole`. It bypasses layers and scopes. Use distinct assets or role-based subscriptions when players must not share signals.

Built-in listener and channel types: Void, Bool, Int, Float, String, Vector2, Vector3, Color, and GameObject. Use `WireVoidEvent.Raise()` for a signal without data.

### Subscription diagnostics

Pass a reusable `List<WireSubscriptionInfo>` to `WireEvents.CopyDiagnostics` to inspect bindings, state, delivery counts, and last delivery frame. This preview exposes diagnostics in code; it does not include a dedicated subscription window or custom listener test buttons.

---

## Code-Based Connections

Wire can be used without adding a WireLink component.

Use `WireScope.Instance.Select<T>()` to create a reusable typed view.

```csharp
using UnityEngine;
using Wire;

public sealed class CameraTargetReader : MonoBehaviour
{
    [SerializeField] private WireRole targetRole;

    private Wire<Transform> targetWire;

    private void Awake()
    {
        targetWire =
            WireScope.Instance.Select<Transform>(
                targetRole,
                0);
    }

    private void LateUpdate()
    {
        if (!targetWire.TryGet(out var target))
            return;

        transform.LookAt(target);
    }
}
```

### Cache the Wire, Not the Result

Recommended:

```csharp
private Wire<Transform> targetWire;
```

```csharp
targetWire.TryGet(out var target);
```

A previously resolved provider may disappear or be replaced.

Caching the typed view allows subsequent reads to resolve the
current available provider.

### WireLink vs Wire<T>

| Capability | WireLink | Wire<T> |
|---|---|---|
| Inspector configuration | Built-in | Custom fields |
| Requires a WireLink component | Yes | No |
| Built-in link visualization | Yes | No |
| Runtime layer changes | SetLayer | New selection |
| Designer-friendly | Yes | Less suitable |
| Code-driven configuration | Yes | Yes |

Start with WireLink unless code-based selection provides a
specific advantage.

### Explicit Scope Binding

The default registry is available through:

```csharp
WireScope.Instance
```

Links and exports can also be explicitly bound to an existing scope.

```csharp
link.Bind(scope);
export.Bind(scope);
```

Disconnect explicitly:

```csharp
link.Bind(null);
export.Bind(null);
```

Restore global binding:

```csharp
link.Bind(WireScope.Instance);
export.Bind(WireScope.Instance);
```

Explicit scopes are useful for isolated contexts and testing.

They are not required for ordinary scene usage.

---

## Object Lifecycle

WireExport manages registration through Unity lifecycle callbacks.

```mermaid
flowchart TD
    A[GameObject Enabled] --> B[WireExport.OnEnable]
    B --> C[Register Provider]
    C --> D[Available to Consumers]
    D --> E[WireExport.OnDisable]
    E --> F[Remove Registration]
```

This supports:

- Object pooling
- Player respawning
- Enemy spawning
- Equipment replacement
- Additive scenes
- Runtime-created services

### Initialization Order

Do not assume every provider has registered during `Awake`.

```csharp
private void Awake()
{
    link.TryGet<PlayerHealth>(out var health);

    // Another object may not have registered yet.
}
```

For connections that can appear later, resolve when needed.

```csharp
private void Update()
{
    if (!link.TryGet<PlayerHealth>(out var health))
        return;

    // Use the available provider.
}
```

For initialization that must happen exactly once, explicitly
coordinate readiness in your composition or bootstrap code.

Wire is not an execution-order manager.

---

## Editor Tools

Wire includes editor tools for understanding and debugging
connections.

### Menu Reference

| Action | Menu |
|---|---|
| Create Role | Assets → Create → Wire → Role |
| Open Monitor | Tools → Wire → Open Monitor |
| Open Monitor | Window → Wire Monitor |
| Toggle Scene Lines | Tools → Wire → Toggle Scene Lines |
| Audit Scene | Tools → Wire → Audit Scene |
| Audit All Scenes | Tools → Wire → Audit All Scenes |

### WireLink Inspector

Inspect a configured WireLink to investigate:

- Assigned Role
- Layer configuration
- Candidate providers
- Missing configuration
- Potentially ambiguous connections

### WireExport Inspector

Inspect a provider to verify:

- Assigned Role
- Published Source
- Layer configuration
- Runtime registration

### WireRole Inspector

Select a WireRole asset to inspect its relationship with
configured providers and consumers.

### Wire Monitor

Open:

**Tools → Wire → Open Monitor**

The monitor provides a centralized view of:

- Roles
- Links
- Exports
- Layers
- Candidate connections
- Runtime registrations
- Potential connection problems

#### Edit Mode

Connections are estimated from configured scene components.

Use Edit Mode for authoring and configuration.

#### Play Mode

The monitor reads the live global registry.

Use Play Mode to investigate:

- Runtime-spawned providers
- Registration changes
- Layer changes
- Provider removal
- Additive scenes

### Scene View Connections

Open:

**Tools → Wire → Toggle Scene Lines**

Scene View lines help visualize relationships between consumers
and candidate providers.

These visualizations are editor-only.

### Hierarchy Indicators

Hierarchy indicators identify GameObjects containing Wire components.

```text
Hierarchy
├── Player                  [E]
├── Main Camera             [L]
├── Weapon                  [E][L]
├── HealthBar               [L]
└── AudioService            [E]
```

- **E:** WireExport
- **L:** WireLink

An object can contain both providers and consumers.

### Scene Audit

Open:

**Tools → Wire → Audit Scene**

Use the audit to identify missing configuration and suspicious
connections in the current scene.

### All Scenes Audit

Open:

**Tools → Wire → Audit All Scenes**

Save your current work before running a project-wide audit.

A scene may intentionally depend on providers from another
additively loaded scene.

Audit warnings should be investigated rather than automatically
treated as gameplay errors.

### Diagnostic Limitations

Editor tools identify candidate connections.

They cannot always determine which generic type or optional ID
a gameplay script will request.

For example:

```csharp
link.TryGet<PlayerHealth>(out var health);
```

And:

```csharp
link.TryGet<Transform>(out var target);
```

Are different requests even when using the same WireLink.

The runtime result of `Resolve<T>()` is authoritative.

---

## Performance

Wire is intended for main-thread Unity usage.

### Recommended

Reuse destination collections.

```csharp
private readonly List<Enemy> enemies =
    new List<Enemy>(64);
```

```csharp
enemiesLink.CopyTo(enemies);
```

Cache typed Wire views.

```csharp
private Wire<IHealthOutput> healthWire;
```

Resolve references when needed.

```csharp
if (weaponLink.TryGet<Weapon>(out var weapon))
{
    weapon.TryFire();
}
```

### Avoid

Creating new collections every frame:

```csharp
private void Update()
{
    var enemies = new List<Enemy>();

    link.CopyTo(enemies);
}
```

Repeatedly creating typed selections every frame:

```csharp
private void Update()
{
    var wire =
        WireScope.Instance.Select<Enemy>(role, 0);
}
```

Also avoid:

- Replacing ordinary local component references with Wire.
- Accessing Wire from background threads.
- Accessing Wire from Unity Jobs.
- Using Wire as a spatial partitioning system.
- Performing unnecessary repeated queries.

Wire avoids temporary collection allocations during normal
resolution, but matching providers still requires processing.

Profile large-scale usage in your actual game.

---

## Troubleshooting

### Wire returns Missing

Verify that:

1. Both components reference the same WireRole asset.
2. The WireExport has a Source assigned.
3. The requested type matches the published component.
4. The provider has registered.
5. The WireExport is enabled.
6. The layers match.
7. Both components use the same scope.
8. Any requested ID matches the provider.

### Wire returns Ambiguous

Multiple providers match a single-provider request.

Example:

```text
Player A → PlayerHealth, Layer 0
Player B → PlayerHealth, Layer 0

HUD      → PlayerHealth, Layer 0
```

Possible solutions:

- Assign separate positive layers.
- Use separate Roles for different responsibilities.
- Remove unintended duplicate exports.
- Use `CopyTo()` when multiple providers are expected.

Do not arbitrarily select the first provider to hide ambiguity.

### Inspector shows a provider but TryGet fails

Check the exported component type.

```csharp
link.TryGet<Rigidbody>(out var body);
```

Will not resolve when the published Source is a Transform.

Wire does not automatically search the provider GameObject
for another component.

Publish the actual required component.

### Both players receive the same provider

Check whether the provider is on layer `0`.

Global providers are visible to all positive layers.

Also check whether the consumer is on layer `0`, because a global
consumer sees all layers.

### Connection disappears when an object is disabled

Disabling a WireExport removes its registration.

Enabling it registers the provider again.

### Connection works in one scene but not another

Inspect the Wire Monitor during Play Mode.

The global registry works across loaded scenes, but providers must
actually exist and be registered.

Wire does not automatically load scenes or instantiate services.

### Connection fails during Awake

Another GameObject may not have registered yet.

Resolve when needed or explicitly coordinate initialization.

---

## Project Structure

A recommended project organization:

```text
Assets/
├── Wire/
│   ├── Runtime/
│   └── Editor/
│
└── Game/
    ├── WireRoles/
    │   ├── Player/
    │   │   ├── PlayerHealth.asset
    │   │   ├── CameraTarget.asset
    │   │   └── EquippedWeapon.asset
    │   │
    │   ├── World/
    │   │   ├── Enemy.asset
    │   │   └── Collectible.asset
    │   │
    │   └── Services/
    │       ├── GameAudio.asset
    │       └── SaveService.asset
    │
    ├── Features/
    │   ├── Health/
    │   ├── Weapon/
    │   ├── Camera/
    │   └── HUD/
    │
    ├── Composition/
    │   ├── PlayerSpawner.cs
    │   └── WireLayerSetup.cs
    │
    ├── Prefabs/
    └── Scenes/
```

Keep the Wire package independent of your game.

Your game can depend on Wire.

Wire should not depend on your game.

### Role Naming

Name Roles according to responsibilities rather than individual
scene objects.

| Avoid | Prefer |
|---|---|
| Player1 | PlayerTarget |
| Player2 | PlayerTarget with another layer |
| RedGunObject | EquippedWeapon |
| MainCameraObject | GameplayCamera |
| Manager1 | AudioService |
| HealthScript | PlayerHealth |
| Target01 | AimTarget |

Avoid creating separate assets for every player instance.

```text
Player1Health.asset
Player2Health.asset
Player3Health.asset
```

Prefer:

```text
PlayerHealth.asset

Player 1 → Layer 1
Player 2 → Layer 2
Player 3 → Layer 3
```

Use Roles for meaning.

Use Layers for context.

---

## Design Principles

Wire follows a simple separation of responsibilities.

```mermaid
flowchart TD
    Input[Unity Input / AI] --> Driver[Driver]
    Driver -->|WireLink| Request[Feature Input]
    Request --> Rules[Gameplay Rules]
    Rules --> State[Authoritative State]
    State --> Output[Feature Output]
    Output -->|WireExport + WireLink| View[Presentation]
```

| Responsibility | Owner |
|---|---|
| Connection identity | WireRole |
| Publishing references | WireExport |
| Requesting references | WireLink |
| Context isolation | Layer |
| Receiving requests | Feature Input |
| Gameplay decisions | Rules |
| Authoritative data | State |
| Exposing information | Feature Output |
| Rendering information | Presentation |
| Assembling features | Composition |

### What Wire Does

- Publishes component references.
- Discovers matching providers.
- Filters providers by Role, type, layer, and optional ID.
- Reports resolution failures.
- Supports independent feature composition.

### What Wire Does Not Do

- Decide gameplay rules.
- Choose attack targets.
- Control execution order.
- Determine authorization.
- Resolve gameplay conflicts.
- Manage scene loading.
- Instantiate missing dependencies.
- Replace Unity's local component APIs.
- Provide networking or replication.
- Enforce application-specific Input and Output contracts.

Wire is a connection mechanism, not a gameplay framework.

---

## API Reference

### WireLink

```csharp
bool TryGet<T>(
    out T value,
    ulong? id = null)
    where T : class;
```

```csharp
WireState Resolve<T>(
    out T value,
    ulong? id = null)
    where T : class;
```

```csharp
int CopyTo<T>(
    List<T> destination,
    ulong? id = null)
    where T : class;
```

```csharp
void SetLayer(int layer);
```

```csharp
void Bind(WireScope scope);
```

### WireExport

```csharp
void SetLayer(int layer);
```

```csharp
void Bind(WireScope scope);
```

### Wire<T>

```csharp
bool TryGet(out T value);
```

```csharp
WireState Resolve(out T value);
```

```csharp
int CopyTo(List<T> destination);
```

### WireScope

Access the global registry:

```csharp
WireScope.Instance
```

Create a typed selection:

```csharp
WireScope.Instance.Select<Transform>(role, 0);
```

### Quick Reference

```csharp
using Wire;
```

```csharp
[SerializeField] private WireLink link;
```

```csharp
// Request one provider.
link.TryGet<PlayerHealth>(out var health);
```

```csharp
// Request a provider with diagnostics.
WireState state =
    link.Resolve<PlayerHealth>(out var health);
```

```csharp
// Collect multiple providers.
link.CopyTo(enemies);
```

```csharp
// Request an interface.
link.TryGet<IWeaponInput>(out var weapon);
```

```csharp
// Change consumer context.
link.SetLayer(2);
```

```csharp
// Change provider context.
export.SetLayer(2);
```

```csharp
// Create a typed connection.
Wire<Transform> target =
    WireScope.Instance.Select<Transform>(role, 1);
```

```csharp
// Read a typed connection.
target.TryGet(out var transform);
```

---

## Philosophy

> Use Unity for local references.
>
> Use Wire for external references.
>
> Use Roles for meaning.
>
> Use Layers for context.
>
> Keep gameplay decisions explicit.
>
> Let features own their behavior.
