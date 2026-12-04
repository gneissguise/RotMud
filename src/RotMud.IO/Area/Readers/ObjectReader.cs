using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.IO.Lexing;
using Context = RotMud.IO.Area.AreaLoader.LoadContext;

namespace RotMud.IO.Area.Readers;

/// <summary>The object section reader.</summary>
internal sealed class ObjectReader : ISectionReader
{
    /// <inheritdoc />
    public void Read(ReadOnlySpan<char> section, ref AreaSpanLexer lexer, Context context)
    {
        if (section.Equals("OBJECTS", StringComparison.OrdinalIgnoreCase))
        {
            ParseObjects(ref lexer, context);
            return;
        }

        ParseOldObjects(ref lexer, context);
    }

    private void ParseObjects(ref AreaSpanLexer lexer, Context context)
    {
        context.RequireHeader(ref lexer);

        while (true)
        {
            context.ExpectHash(ref lexer);
            int vnum = lexer.ReadNumber();
            if (vnum == 0)
            {
                break;
            }

            if (context._objectsByVnum.ContainsKey(vnum))
            {
                throw context.Error(ref lexer, $"Duplicate object vnum {vnum}.");
            }

            string name = Context.ReadString(ref lexer);
            string shortDescr = Context.ReadString(ref lexer);
            string description = Context.ReadString(ref lexer);
            string material = Context.ReadString(ref lexer);
            int itemType = AreaLookups.LookupItemType(Context.ReadWord(ref lexer));
            ulong extraFlags = lexer.ReadFlag();
            ulong wearFlags = lexer.ReadFlag();

            int[] value = ReadObjectValues(ref lexer, itemType, context);

            int level = lexer.ReadNumber();
            int weight = lexer.ReadNumber();
            int cost = lexer.ReadNumber();
            int condition = context.ReadCondition(ref lexer);

            List<AffectData> affects = [];
            List<ExtraDescription> extras = [];
            int clan = 0;
            int classNumber = 0;
            bool clanSeen = false;
            bool classSeen = false;

            while (true)
            {
                char letter = lexer.ReadLetter();

                if (letter == 'A')
                {
                    affects.Add(new AffectData
                    {
                        Where = AffectWhere.Object,
                        Level = level,
                        Location = lexer.ReadNumber(),
                        Modifier = lexer.ReadNumber(),
                    });
                }
                else if (letter == 'F')
                {
                    AffectWhere where = context.ReadAffectWhere(ref lexer);
                    int location = lexer.ReadNumber();
                    int modifier = lexer.ReadNumber();
                    ulong bitVector = lexer.ReadFlag();
                    affects.Add(new AffectData
                    {
                        Where = where,
                        Level = level,
                        Location = location,
                        Modifier = modifier,
                        BitVector = bitVector,
                    });
                }
                else if (letter == 'E')
                {
                    extras.Add(new ExtraDescription
                    {
                        Keywords = Context.ReadString(ref lexer),
                        Description = Context.ReadString(ref lexer),
                    });
                }
                else if (letter == 'C')
                {
                    if (clanSeen)
                    {
                        throw context.Error(ref lexer, $"Duplicate clan block on object {vnum}.");
                    }

                    clanSeen = true;
                    clan = AreaLookups.LookupClan(Context.ReadString(ref lexer));

                    if (itemType == AreaLookups.ItemArmor)
                    {
                        value[0] = 0;
                        value[1] = 0;
                        value[2] = 0;
                        value[3] = 0;
                        level = 1;
                        cost = 0;
                    }
                    else if (itemType == AreaLookups.ItemWeapon)
                    {
                        value[1] = 1;
                        value[2] = 1;
                        level = 1;
                        cost = 0;
                    }
                }
                else if (letter == 'G')
                {
                    if (classSeen)
                    {
                        throw context.Error(ref lexer, $"Duplicate class block on object {vnum}.");
                    }

                    classSeen = true;
                    classNumber = AreaLookups.LookupClass(Context.ReadString(ref lexer));
                }
                else
                {
                    lexer.PushBack(letter);
                    break;
                }
            }

            var obj = new ObjectData
            {
                Vnum = vnum,
                Name = name,
                ShortDescription = shortDescr,
                Description = description,
                Material = material,
                ItemType = itemType,
                ExtraFlags = (ExtraFlags)extraFlags,
                WearFlags = (WearFlags)wearFlags,
                Value = value,
                Level = level,
                Weight = weight,
                Cost = cost,
                Condition = condition,
                Affects = affects,
                ExtraDescriptions = extras,
                Clan = clan,
                Class = classNumber,
                NewFormat = true,
            };

            context._objects.Add(obj);
            context._objectsByVnum.Add(vnum, obj);
        }
    }


    private int[] ReadObjectValues(ref AreaSpanLexer lexer, int itemType, Context context)
    {
        int[] value = new int[ObjectData.ValueCount];

        switch (itemType)
        {
            case AreaLookups.ItemWeapon:
                value[0] = AreaLookups.LookupWeaponType(Context.ReadWord(ref lexer));
                value[1] = lexer.ReadNumber();
                value[2] = lexer.ReadNumber();
                value[3] = AreaLookups.LookupAttackType(Context.ReadWord(ref lexer));
                value[4] = (int)lexer.ReadFlag();
                break;

            case AreaLookups.ItemContainer:
            case AreaLookups.ItemPit:
                value[0] = lexer.ReadNumber();
                value[1] = (int)lexer.ReadFlag();
                value[2] = lexer.ReadNumber();
                value[3] = lexer.ReadNumber();
                value[4] = lexer.ReadNumber();
                break;

            case AreaLookups.ItemDrinkCon:
            case AreaLookups.ItemFountain:
                value[0] = lexer.ReadNumber();
                value[1] = lexer.ReadNumber();
                value[2] = AreaLookups.LookupLiquid(Context.ReadWord(ref lexer));
                value[3] = lexer.ReadNumber();
                value[4] = lexer.ReadNumber();
                break;

            case AreaLookups.ItemWand:
            case AreaLookups.ItemStaff:
                value[0] = lexer.ReadNumber();
                value[1] = lexer.ReadNumber();
                value[2] = lexer.ReadNumber();
                value[3] = AreaLookups.LookupSkill(Context.ReadWord(ref lexer));
                value[4] = lexer.ReadNumber();
                break;

            case AreaLookups.ItemScroll:
            case AreaLookups.ItemPotion:
            case AreaLookups.ItemPill:
                value[0] = lexer.ReadNumber();
                value[1] = AreaLookups.LookupSkill(Context.ReadWord(ref lexer));
                value[2] = AreaLookups.LookupSkill(Context.ReadWord(ref lexer));
                value[3] = AreaLookups.LookupSkill(Context.ReadWord(ref lexer));
                value[4] = AreaLookups.LookupSkill(Context.ReadWord(ref lexer));
                break;

            default:
                for (int i = 0; i < value.Length; i++)
                {
                    value[i] = (int)lexer.ReadFlag();
                }

                break;
        }

        return value;
    }


    private void ParseOldObjects(ref AreaSpanLexer lexer, Context context)
    {
        context.RequireHeader(ref lexer);

        // Parse the file columns only; convert_objects/convert_object run
        // during Phase 2.4 world assembly.
        while (true)
        {
            context.ExpectHash(ref lexer);
            int vnum = lexer.ReadNumber();
            if (vnum == 0)
            {
                break;
            }

            if (context._objectsByVnum.ContainsKey(vnum))
            {
                throw context.Error(ref lexer, $"Duplicate object vnum {vnum}.");
            }

            string name = Context.ReadString(ref lexer);
            string shortDescr = Context.LowerFirst(Context.ReadString(ref lexer));
            string description = Context.UpperFirst(Context.ReadString(ref lexer));
            _ = Context.ReadString(ref lexer); // Action description, discarded.

            int itemType = lexer.ReadNumber();
            ulong extraFlags = lexer.ReadFlag();
            ulong wearFlags = lexer.ReadFlag();

            int[] value = new int[ObjectData.ValueCount];
            value[0] = lexer.ReadNumber();
            value[1] = lexer.ReadNumber();
            value[2] = lexer.ReadNumber();
            value[3] = lexer.ReadNumber();
            value[4] = 0;

            int weight = lexer.ReadNumber();
            int cost = lexer.ReadNumber();
            _ = lexer.ReadNumber(); // Cost per day, discarded.

            if (itemType == AreaLookups.ItemWeapon
                && (Context.IsName(name, "two") || Context.IsName(name, "two-handed") || Context.IsName(name, "claymore")))
            {
                value[4] |= AreaLookups.TwoHandsWeaponFlag;
            }

            List<AffectData> affects = [];
            List<ExtraDescription> extras = [];

            while (true)
            {
                char letter = lexer.ReadLetter();

                if (letter == 'A')
                {
                    affects.Add(new AffectData
                    {
                        Where = AffectWhere.Object,
                        Level = 20, // db.c uses a fixed level for legacy applies.
                        Location = lexer.ReadNumber(),
                        Modifier = lexer.ReadNumber(),
                    });
                }
                else if (letter == 'E')
                {
                    extras.Add(new ExtraDescription
                    {
                        Keywords = Context.ReadString(ref lexer),
                        Description = Context.ReadString(ref lexer),
                    });
                }
                else
                {
                    lexer.PushBack(letter);
                    break;
                }
            }

            if (itemType == AreaLookups.ItemArmor)
            {
                value[1] = value[0];
                value[2] = value[1];
            }

            switch (itemType)
            {
                case AreaLookups.ItemPill:
                case AreaLookups.ItemPotion:
                case AreaLookups.ItemScroll:
                    value[1] = AreaLookups.LookupSlot(value[1]);
                    value[2] = AreaLookups.LookupSlot(value[2]);
                    value[3] = AreaLookups.LookupSlot(value[3]);
                    value[4] = AreaLookups.LookupSlot(value[4]);
                    break;

                case AreaLookups.ItemStaff:
                case AreaLookups.ItemWand:
                    value[3] = AreaLookups.LookupSlot(value[3]);
                    break;
            }

            var obj = new ObjectData
            {
                Vnum = vnum,
                Name = name,
                ShortDescription = shortDescr,
                Description = description,
                Material = "",
                ItemType = itemType,
                ExtraFlags = (ExtraFlags)extraFlags,
                WearFlags = (WearFlags)wearFlags,
                Value = value,
                Level = 0,
                Weight = weight,
                Cost = cost,
                Condition = 100,
                Affects = affects,
                ExtraDescriptions = extras,
                NewFormat = false,
            };

            context._objects.Add(obj);
            context._objectsByVnum.Add(vnum, obj);
        }
    }
}
