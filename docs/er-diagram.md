# ClutterStock – Entity Relationship Diagram

```mermaid
erDiagram
    Location ||--o{ Room : "has"
    Room |o--o{ Item : "directly contains"
    Item |o--o{ Item : "has inside"

    Location {
        int id PK
        string name
        string description
        datetime created_at
        datetime updated_at
    }

    Room {
        int id PK
        int location_id FK
        string name
        string description
        datetime created_at
        datetime updated_at
    }

    Item {
        int id PK
        int room_id FK "null when inside an item"
        int parent_item_id FK "null when directly in a room"
        string name
        string description
        string category
        string notes
        string status
        int quantity
        jsonb attributes
        datetime created_at
        datetime updated_at
    }
```

## Relationships

| From   | To     | Cardinality | Description                    |
|--------|--------|-------------|--------------------------------|
| Location | Room  | 1 : N       | One location has many rooms.   |
| Room   | Item   | 0..1 : N    | One room directly contains many items. |
| Item   | Item   | 0..1 : N    | One item has many items inside. |

## Notes

- **Location**: Top-level place (e.g. "Home", "Garage", "Storage unit").
- **Room**: Room or zone within a location (e.g. "Garage – workbench", "Office").
- **Item**: Stored thing (electronics, parts, homelab gear, etc.), including the things that hold other
  items: a box, a drawer, a computer.
- An item is either directly in a room or inside another item, never both or neither (`CK_Item_Placement`).
  The room of a nested item is derived when it is read, so moving a container moves its contents.
- Deleting a location or a room cascades to the items directly in it. An item with items inside can't be
  deleted, so a delete that would reach one is rejected as a whole.
