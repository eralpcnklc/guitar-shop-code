# Guitar Shop Simulator— Co-op Shop Simulation (Code Showcase)

A 2-player co-op guitar shop simulation built with **Unity** and **Netcode for GameObjects (NGO)**.
Players order stock, carry boxes, fill shelves, set prices and serve AI customers together.

> **Work in progress.** This repository contains the gameplay scripts only (no art, audio or third-party assets), so it is meant for reading, not for opening in Unity.

**Gameplay video:** https://youtu.be/4f4LtFgPIBw

---

## Highlights

- **Server-authoritative design.** Clients only send requests ("I want to take an item from slot 3"). The host validates the player, the distance and the rules, then changes the state. Prices and order costs are always calculated on the host.
- **Race-condition safe.** Requests are processed in order on the host and every request re-checks the current state, so two players grabbing the last item never duplicate or lose it.
- **State vs. visuals.** Shelf contents are synced as small `{productId, count}` entries in a `NetworkList`; every client builds the visuals locally. Items only become network objects when a player picks them up.
- **Customer AI.** A host-driven state machine with NavMesh: customers browse shelves, reserve slots so two customers never chase the same item, decide based on price tolerance, lose patience, and queue at checkout.
- **Testable rules.** Gameplay rules (pricing, placement) live in plain C# classes outside MonoBehaviours and are covered by Unity Test Runner unit tests.

## How a request flows

```mermaid
sequenceDiagram
    participant C as Client
    participant H as Host
    participant A as All peers
    C->>H: RequestTakeRpc(slotIndex)
    H->>H: Validate player, distance, item
    H->>H: Evaluate rules (same code the client uses for its UI hint)
    H->>H: Shelf -1, box +1 (same frame)
    H-->>A: NetworkList / NetworkVariable sync
    A->>A: Each peer redraws its visuals locally
```

## Code tour

| Folder | Start here | What it shows |
|---|---|---|
| `Interaction` | `IInteractable`, `PlayerInteractor` | Interface-based interaction with raycast targeting and context-aware prompts |
| `Items` | `PickupItem`, `ProductBox`, `LooseProduct` | Networked pickup/carry/drop, inheritance via `ItemHolder` (players and NPCs share one path) |
| `Shop` | `DisplayFurniture`, `DisplaySlot`, `DisplaySlotView` | Shelf system: one `NetworkList` per furniture, shared rule evaluation, object pooling for visuals |
| `Shop` | `OrderService`, `DeliveryZone` | Ordering and delivery: host-side cost calculation, rate limiting, spawn queue, free-spot search |
| `Shop` | `CheckoutCounter`, `SalesBoard` | Checkout queue, sale events, synced sales board |
| `Shop` | `NetworkToggle`, `ShopDoor`, `LightSwitch` | Abstract base class for networked toggles (RPC request + host validation) |
| `Customers` | `Customer`, `CustomerDirector` | Customer AI state machine |
| `Audio` | `SoundManager` | Singleton sound manager; one-shot events sent with `SendTo.Everyone` RPCs |
| `Logic` + `Tests` | `PriceRules`, `PriceRulesTests` | Plain C# rules with unit tests |

## How it was built

I built this project with an **AI-assisted workflow**: I designed the systems and the multiplayer architecture, then reviewed, debugged and extended the generated code until I could explain every part of it.

Features I wrote myself include the **networked door and light switch** (and the `NetworkToggle` base class they share), the **sales board**, the **sound manager**, **per-product box sizing**,IK-Based hand placement , NetworkInteractable refactor , fixed box shapes, thrash bin and the **unit tests**. I also modeled the door and the light switch in Blender.
## Tech

Unity 6 · C# · Netcode for GameObjects · NavMesh · Unity Test Runner (NUnit) · Git LFS

## Next up

- Repair station for damaged products
- Custom product models
- Relay support for online play without port setup

---

**Eralp Çinkılıç** — Junior Game Developer
[LinkedIn](https://www.linkedin.com/in/eralpcnklc) · [GitHub](https://github.com/eralpcnklc)
