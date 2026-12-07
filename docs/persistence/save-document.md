# The Character Document

**Status:** Reference. The JSON body stored in `characters.data`: its version chain,
the migrator steps, a real document taken from the store, and the rules each field
follows. Checked against the port and against a stored row on 2026-11-04.

The document carries its shape in a `version` property, which is the field
`CharacterSaveData.CurrentVersion` writes. It is serialized by a source-generated
`JsonSerializerContext`, so the serializer never reflects over the type and never
allocates metadata at runtime, and the keys are camelCase in declaration order.

One row, one column, one index seek: the body trades normal form for hydration
speed. The database around it is in [schema](schema.md), and the path the document
travels is in [the save path](save-path.md).

## 1. The version chain

`SaveDataMigrator` decides what the read path does with a stored version:

| Stored version | Result |
| --- | --- |
| Above `CurrentVersion` | Refused as `NewerBuild`. The login answers with `LoginFlow.IncompatibleCharacterMessage` and closes with 4003, and the row is left exactly as it was, so a downgrade costs nothing but the session. |
| Equal to `CurrentVersion` | Returned as it stands, with no copy and no step. |
| `0`, or no `version` property at all | Walked through the ordered step list and returned at the current version. The source-generated reader leaves an absent member at default, so a body written before the property existed is the same case as an explicit zero. |
| Below `0` | Refused as `UnknownOlder`, because no build has ever written it. |

The migrated document is the login's working copy; the row keeps its old version until the
character is next saved. Nothing on the read path writes.

## 2. The migrator steps

The step list is a chain, one entry per version it produces:

| Step | What it repairs |
| --- | --- |
| 1 | Stamps the version, so a body that predates the property has a starting point. |
| 2 | Grants the bonus skills the character's race hands out, which `fread_char` re-adds on every load in the source. A skill already trained is left alone. |
| 3 | Seeds the four condition counters on a body that has no `conditions` array, which would otherwise log in hungry. A body that carries them keeps them. |
| 4 | Stamps the version that introduced the instance half of a carried object. Nothing is rewritten: an item body without the new keys restores each of them from its prototype. |
| 5 | Stamps the version that introduced the character affect list. An older body has no such key, so it loads with no affects and keeps the `affectedBy` and `shieldedBy` vectors it stored, because a bit can be justified by worn equipment that the login re-wears. |
| 6 | Stamps the version that introduced `itemType`, the one object column a death cry can diverge from its prototype. Nothing else moves. |

## 3. A real document

This is a stored row, read with
`sqlite3 -readonly content/data/rotmud.db "select data from characters where name_normalized = 'torvold'"`.
Everything is as it sits in the column, in declaration order with no whitespace,
except the two dense arrays: `learned` and `knownGroups` have one entry per table
slot, so they are cut short here and the cut is marked with `...`. Nothing else is
trimmed or reordered.

```json
{
  "version": 6,
  "name": "Torvold",
  "nameNormalized": "torvold",
  "shortDescription": "",
  "longDescription": "",
  "description": "",
  "level": 110,
  "trust": 0,
  "sex": 2,
  "class": 12,
  "race": 19,
  "position": 8,
  "defaultPosition": 8,
  "act": 8194,
  "affectedBy": 372244488,
  "shieldedBy": 24576,
  "comm": 75776,
  "wiznet": 0,
  "prompt": "",
  "creationPoints": 51,
  "title": "the Implementor",
  "whoDescription": "",
  "practice": 219,
  "learned": [0, 87, 0, 75, 75, 0, 1, 77, 1, 75, 0, 0, 0, 76, 0, 0, 1, 1, 75, 76, ...],
  "train": 50,
  "knownGroups": [true, false, false, false, true, false, true, ...],
  "noteReadStamps": [0, 0, 0, 0, 0, 0],
  "prefix": "",
  "aliases": [],
  "forgotten": [],
  "dupes": [],
  "bamfIn": "",
  "bamfOut": "",
  "gotoPoint": 0,
  "color": 0,
  "channelColours": "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAA==",
  "experience": 2015,
  "alignment": 9,
  "hitRoll": 109,
  "clan": 0,
  "clead": 0,
  "questPoints": 0,
  "tier": 0,
  "invited": 0,
  "lines": 22,
  "damRoll": 204,
  "damageCount": 0,
  "damageSides": 0,
  "damageBonus": 0,
  "damageType": 0,
  "armorClass": [-1347, -1348, -1347, -1271],
  "permStats": [25, 25, 25, 25, 25],
  "modStats": [36, 10, 10, 11, 24],
  "offense": 0,
  "immunity": 2,
  "resistance": 14,
  "vulnerability": 0,
  "form": 2101377,
  "parts": 2047,
  "size": 5,
  "material": "none",
  "group": 0,
  "security": 0,
  "trueSex": 1,
  "invisLevel": 0,
  "incogLevel": 0,
  "ghostLevel": 0,
  "conditions": [0, 48, 48, 48],
  "wimpy": 0,
  "savingThrow": -20,
  "hit": 922,
  "maxHit": 6290,
  "mana": 1086,
  "maxMana": 5820,
  "move": 1003,
  "maxMove": 1260,
  "platinum": 0,
  "gold": 18,
  "silver": 0,
  "played": 9819,
  "lastLevel": 0,
  "items": [
    {
      "vnum": 11725,
      "level": 95,
      "wearLoc": 13,
      "timer": 0,
      "enchanted": false,
      "value": [21, 21, 21, 17, 0],
      "keywords": "white ((-*-)) belt treniste",
      "shortDescription": "a white {Y((-*-)){x belt",
      "description": "A gleaming white belt lies here.",
      "extraDescriptions": [],
      "affects": [],
      "extraFlags": 3328,
      "wearFlags": 2049,
      "clan": 0,
      "class": 0,
      "cost": 10000,
      "weight": 30,
      "itemType": null,
      "contents": []
    }
  ],
  "affects": [],
  "roomVnum": 3001,
  "petVnum": 0,
  "pet": null,
  "savedAt": "2026-11-05T00:36:16.3506158+00:00"
}
```

The encodings that surprise a reader, and why:

| Field | Encoding | Why |
| --- | --- | --- |
| `act`, `affectedBy`, `shieldedBy`, `comm`, `wiznet`, `offense`, `immunity`, `resistance`, `vulnerability`, `form`, `parts`, and the item's `extraFlags` and `wearFlags` | JSON numbers, unsigned 64-bit | They are `ulong` properties and nothing registers a converter, so the serializer writes them as numbers. A JavaScript consumer that parses them as doubles loses precision above 2^53, where `PLR_LONER` and the higher player bits live, so anything outside .NET must treat the value as a string before parsing it. |
| `channelColours` | Base64 | It is a `byte[]`, in palette order, where 0 keeps the channel's own colour. |
| `learned` | Dense `int` array | One percentage per `skill_table` slot, in table order. |
| `knownGroups` | Dense `bool` array | One flag per `group_table` slot, for the same reason. |
| `noteReadStamps` | Six numbers | The newest posting stamp read on each board, not a list per note. |
| `conditions` | `[drunk, full, thirst, hunger]` | The source's `Cnd` order. A full stomach reads 48, which is `Conditions.Maximum`. |
| `wearLoc` | `-1` when carried, otherwise a `WearSlots` value | A worn object is a carried object with a slot, so there is no second list. |
| `itemType` | `null` | Null means "take the prototype's". Only a death cry that changed an object's type writes a number here. |
| `affects` | Nullable list | An absent key and an empty list both mean no affects. |
| `played`, `lastLevel` | Whole seconds and hours | The source's `Plyd` and `LLev`. |
| `savedAt` | ISO 8601 with the offset and fractional seconds | The injected clock's value at the moment of the snapshot. |

## 4. Field rules

- **Flag vectors are 64-bit.** `ulong` values above 2^53 lose precision if a consumer parses them
  as JSON numbers in JavaScript, which is why the encoding table above matters. In .NET they are
  read and written exactly, with no converter in the way.
- **Vitals use `short` and cap at 32,767.** `maxHit`, `maxMana`, `maxMove` are
  derived from class, level, and constitution, but the saved maxima are
  authoritative for restoring the character.
- **`stun` is absent on purpose.** It is a combat-round counter, and a restart must
  not restore one.
- **Currency is 3-tier.** Platinum, gold, and silver only, as three `long`
  fields. `Currency.Normalize` runs before save so no field exceeds its base:
  silver < 100, gold < 100.
- **Played time is a banked counter.** `played` and `lastLevel` are the source's
  `Plyd` and `LLev` keys, both whole numbers. The bank is raised at write time by
  adding the session that is ending, so nothing has to be flushed on a logout. The
  session's own start, `logon`, is deliberately absent: it is a host timestamp for
  the current connection, not part of the character.
- **A carried object carries its own half.** `items` holds one entry per object, nested for
  contents, and each entry keeps what an edit can change: `keywords`, `shortDescription`, and
  `description` (which `set obj` and `restring` write), `extraDescriptions` (which `sign`
  writes), `affects` (where an enchant and acid's `APPLY_AC` etch live), `extraFlags`,
  `wearFlags`, `clan`, `class`, `cost`, and `weight`. Every one of those is nullable and null
  means "take the prototype's value", because a restring may legitimately write an empty string
  and the fallback cannot be inferred from the value.
- **A character's affects travel too.** `affects` holds one entry per live affect on the character
  and on the pet, the `Affc` line of `fwrite_char` and `fwrite_pet`: the skill slot, `where`,
  level, duration, modifier, location, and bit vector. A duration of `-1` is a permanent effect.
  The record is what lets a flag expire and what the poison tick reads, so it outweighs the
  vectors: two of the seven fields would restore the flags alone and nothing would ever wear off.
  A spell's numeric modifier is not applied again on load, because the stored armour class, hit
  roll, damage roll, stat modifiers, and saving throw already include it.
- **Hunger, the wimp threshold, and the saving throw are carried.** `conditions`
  is the four-counter `Cnd` key in the source's order (drunk, full, thirst,
  hunger), `wimpy` is `Wimp`, and `savingThrow` is `Save`. All three are live
  state rather than derived figures, so a character who logs out hungry logs in
  hungry, and the wimp-out they set survives. A body that predates the keys keeps
  a new character's counters and zero for the other two.
- **Skills are a dense `learned` array.** `CharacterSaveData.Learned` holds one
  percentage per `skill_table` slot, in table order, because the generated table
  is fixed at build time and a slot index is what every skill check needs. A
  document written by a table of a different length is normalised on load by
  taking the shorter of the two.
- **Held groups are a parallel `knownGroups` array.** `CharacterSaveData.KnownGroups`
  holds one flag per `group_table` slot, in table order, for the same reason and
  with the same normalisation. It is not derived from `learned`: a character can
  hold a group while one of its members is still at one percent, and `gain`
  refuses a group that is already held.
- **The `wiznet` vector and the `who` card travel with the character.** `CharacterSaveData.Wiznet`
  is the twenty-bit staff preference word the `wiznet` command toggles, and `WhoDescription` is the
  ten-column card `string <name> who` writes. Both are preferences a player would expect to survive
  a reconnect, and neither is derivable from anything else in the document.
- **Board read state is six stamps, not six lists.** `CharacterSaveData.NoteReadStamps`
  holds the newest posting stamp the character has read on each board, dense by
  board kind. A note is unread when its own stamp is newer, so nothing per note
  has to be stored and `catchup` is one assignment. The boards themselves are not
  in the character document: they are world state, stored in the `notes` table.
- **Carried objects are persisted as a recursive item tree.** `CharacterSaveData`
  stores a flat `items` list in carrying order, and each entry nests its own
  `contents`. An entry keeps the prototype vnum, the per-instance level, the wear
  slot, the timer, the enchanted flag, and the five `value` slots, because those
  are the only things that can differ from the prototype. Hydration goes through
  `ApplyTo(character, world)`: the world turns each vnum back into an instance, and
  an entry whose vnum is no longer loaded is dropped rather than guessed at.
  Equipment is not a separate list; a worn object is a carried object whose
  `wearLoc` is not `WearSlots.None`.
- **Affects mirror `AFFECT_DATA`**: type, where, level, duration, modifier,
  location, bitvector.
- **Containers are recursive.** `contents` may nest. Enforce the legacy
  `MAX_NEST` limit of 100 while saving and refuse deeper graphs with a
  diagnostic.
- **`version` is mandatory on write and tolerated when absent.** Every document this build writes
  carries `CurrentVersion`. A stored body that names a version this build does not know is refused
  whole rather than read halfway, and a body with no version at all is stepped forward from the
  oldest shape.
- **Player preferences travel with the character.** `title`, `description`, `prefix`, `color`,
  `channelColours`, `aliases`, and `forgotten` are the state the preference verbs write. `aliases`
  is an ordered list of name and substitution pairs, capped at five on load as well as on write,
  and `forgotten` is the list of names the channel broadcast skips. `channelColours` is a short
  byte array in palette order, where 0 keeps the channel's own colour; a document with more
  entries than the palette has slots is trimmed rather than rejected.
- **Room references travel as vnums.** `roomVnum` is the room the character stood in, or 0 when
  nowhere, and it is resolved against the loaded world at login. An unknown vnum falls back to the
  start room rather than failing the login.

## Related

- [Schema](schema.md): the tables, migrations, and the stores around this column.
- [Save path](save-path.md): the write and read paths, the creation path, and the operating notes.
- [Character implementations](../reference/command-implementations.md): the verbs that write these
  fields.
