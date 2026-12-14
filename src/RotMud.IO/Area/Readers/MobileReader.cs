using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.IO.Lexing;
using Context = RotMud.IO.Area.AreaLoader.LoadContext;

namespace RotMud.IO.Area.Readers;

/// <summary>The mobile section reader.</summary>
internal sealed class MobileReader : ISectionReader
{
    /// <inheritdoc />
    public void Read(ReadOnlySpan<char> section, ref AreaSpanLexer lexer, Context context)
    {
        if (section.Equals("MOBILES", StringComparison.OrdinalIgnoreCase))
        {
            ParseMobiles(ref lexer, context);
            return;
        }

        ParseOldMobiles(ref lexer, context);
    }

    private static void ParseMobiles(ref AreaSpanLexer lexer, Context context)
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

            if (context._mobilesByVnum.ContainsKey(vnum))
            {
                throw context.Error(ref lexer, $"Duplicate mobile vnum {vnum}.");
            }

            string playerName = Context.ReadString(ref lexer);
            string shortDescr = Context.ReadString(ref lexer);
            string longDescr = Context.UpperFirst(Context.ReadString(ref lexer));
            string description = Context.UpperFirst(Context.ReadString(ref lexer));
            int race = AreaLookups.LookupRace(Context.ReadString(ref lexer));
            RaceEntry raceEntry = AreaLookups.GetRace(race);

            ulong act = lexer.ReadFlag() | (ulong)ActFlags.IsNpc | (ulong)raceEntry.Act;
            ulong affected = lexer.ReadFlag() | (ulong)raceEntry.Affected;
            ulong shielded = (context._romMobileLayout ? 0 : lexer.ReadFlag())
                | (ulong)raceEntry.Shielded;
            int alignment = lexer.ReadNumber();
            int group = lexer.ReadNumber();
            int level = lexer.ReadNumber();
            int hitRoll = lexer.ReadNumber();
            DiceRoll hit = context.ReadDice(ref lexer);
            DiceRoll mana = context.ReadDice(ref lexer);
            DiceRoll damage = context.ReadDice(ref lexer);
            int damageType = AreaLookups.LookupAttackType(Context.ReadWord(ref lexer));

            int[] armorClass = new int[MobileData.ArmorClassCount];
            for (int i = 0; i < armorClass.Length; i++)
            {
                armorClass[i] = lexer.ReadNumber() * 10;
            }

            ulong offense = lexer.ReadFlag() | (ulong)raceEntry.Offense;
            ulong immunity = lexer.ReadFlag() | (ulong)raceEntry.Immunity;
            ulong resistance = lexer.ReadFlag() | (ulong)raceEntry.Resistance;
            ulong vulnerability = lexer.ReadFlag() | (ulong)raceEntry.Vulnerability;
            int startPosition = AreaLookups.LookupPosition(Context.ReadWord(ref lexer));
            int defaultPosition = AreaLookups.LookupPosition(Context.ReadWord(ref lexer));
            int sex = AreaLookups.LookupSex(Context.ReadWord(ref lexer));
            long wealth = lexer.ReadNumber();
            ulong form = lexer.ReadFlag() | (ulong)raceEntry.Form;
            ulong parts = lexer.ReadFlag() | (ulong)raceEntry.Parts;
            int size = AreaLookups.LookupSize(Context.ReadWord(ref lexer));
            string material = Context.ReadWord(ref lexer);

            MobileData mob = new()
            {
                Vnum = vnum,
                PlayerName = playerName,
                ShortDescription = shortDescr,
                LongDescription = longDescr,
                Description = description,
                Race = race,
                Act = (ActFlags)act,
                AffectedBy = (AffectedBy)affected,
                ShieldedBy = (ShieldFlags)shielded,
                Alignment = alignment,
                Group = group,
                Level = level,
                HitRoll = hitRoll,
                Hit = hit,
                Mana = mana,
                Damage = damage,
                DamageType = damageType,
                ArmorClass = armorClass,
                Offense = (OffenseFlags)offense,
                Immunity = (ImmunityFlags)immunity,
                Resistance = (ResistanceFlags)resistance,
                Vulnerability = (VulnerabilityFlags)vulnerability,
                StartPosition = startPosition,
                DefaultPosition = defaultPosition,
                Sex = sex,
                Wealth = wealth,
                Form = (FormFlags)form,
                Parts = (PartFlags)parts,
                Size = size,
                Material = material,
                NewFormat = true,
            };

            mob = ParseMobileBlocks(ref lexer, mob, context);

            context._mobiles.Add(mob);
            context._mobilesByVnum.Add(vnum, mob);
        }
    }


    private static MobileData ParseMobileBlocks(ref AreaSpanLexer lexer, MobileData mob, Context context)
    {
        while (true)
        {
            char letter = lexer.ReadLetter();

            if (letter == 'F')
            {
                ReadOnlySpan<char> field = lexer.ReadWordSpan();
                ulong flags = lexer.ReadFlag();
                mob = RemoveMobileFlag(ref lexer, mob, field, flags, context);
            }
            else if (letter == 'D')
            {
                mob = mob with { DeathDescription = Context.ReadString(ref lexer) };
            }
            else if (letter == 'T')
            {
                mob = mob with { SayDescription = Context.UpperFirst(Context.ReadString(ref lexer)) };
            }
            else if (letter == 'M')
            {
                MobProgTrigger trigger = AreaLookups.LookupTrigger(lexer.ReadWordSpan());
                if (trigger == MobProgTrigger.None)
                {
                    throw context.Error(ref lexer, "Unknown MobProg trigger.");
                }

                int vnum = lexer.ReadNumber();
                string phrase = Context.ReadString(ref lexer);

                // db2.c prepends each binding, so the last record runs first.
                mob.MobProgs.Insert(0, new MobProgBinding
                {
                    Trigger = trigger,
                    Vnum = vnum,
                    Phrase = phrase,
                });
                mob = mob with { MobProgFlags = mob.MobProgFlags | trigger };
            }
            else
            {
                lexer.PushBack(letter);
                return mob;
            }
        }
    }


    private static MobileData RemoveMobileFlag(
        ref AreaSpanLexer lexer,
        MobileData mob,
        ReadOnlySpan<char> field,
        ulong flags,
        Context context)
    {
        if (Context.MatchesField(field, "act"))
        {
            return mob with { Act = (ActFlags)((ulong)mob.Act & ~flags) };
        }

        if (Context.MatchesField(field, "aff"))
        {
            return mob with { AffectedBy = (AffectedBy)((ulong)mob.AffectedBy & ~flags) };
        }

        if (Context.MatchesField(field, "shd"))
        {
            return mob with { ShieldedBy = (ShieldFlags)((ulong)mob.ShieldedBy & ~flags) };
        }

        if (Context.MatchesField(field, "off"))
        {
            return mob with { Offense = (OffenseFlags)((ulong)mob.Offense & ~flags) };
        }

        if (Context.MatchesField(field, "imm"))
        {
            return mob with { Immunity = (ImmunityFlags)((ulong)mob.Immunity & ~flags) };
        }

        if (Context.MatchesField(field, "res"))
        {
            return mob with { Resistance = (ResistanceFlags)((ulong)mob.Resistance & ~flags) };
        }

        if (Context.MatchesField(field, "vul"))
        {
            return mob with { Vulnerability = (VulnerabilityFlags)((ulong)mob.Vulnerability & ~flags) };
        }

        if (Context.MatchesField(field, "for"))
        {
            return mob with { Form = (FormFlags)((ulong)mob.Form & ~flags) };
        }

        if (Context.MatchesField(field, "par"))
        {
            return mob with { Parts = (PartFlags)((ulong)mob.Parts & ~flags) };
        }

        throw context.Error(ref lexer, $"Unknown mobile flag field '{field}'.");
    }


    private static void ParseOldMobiles(ref AreaSpanLexer lexer, Context context)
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

            if (context._mobilesByVnum.ContainsKey(vnum))
            {
                throw context.Error(ref lexer, $"Duplicate mobile vnum {vnum}.");
            }

            string playerName = Context.ReadString(ref lexer);
            string shortDescr = Context.ReadString(ref lexer);
            string longDescr = Context.UpperFirst(Context.ReadString(ref lexer));
            string description = Context.UpperFirst(Context.ReadString(ref lexer));

            ulong act = lexer.ReadFlag() | (ulong)ActFlags.IsNpc;
            ulong affected = lexer.ReadFlag();
            int alignment = lexer.ReadNumber();

            char sentinel = lexer.ReadLetter();
            if (sentinel is not ('S' or 's'))
            {
                throw context.Error(ref lexer, "Legacy mobile is missing the 'S' sentinel.");
            }

            int level = lexer.ReadNumber();

            if (level is < 0 or > Context.MaxLegacyMobileLevel)
            {
                throw context.Error(ref lexer, $"Legacy mobile level {level} is out of range.");
            }

            // Unused stat block: three numbers, then d N + N and N d N + N.
            _ = lexer.ReadNumber();
            _ = lexer.ReadNumber();
            _ = lexer.ReadNumber();
            context.ExpectLetter(ref lexer, 'd', "legacy stat block");
            _ = lexer.ReadNumber();
            context.ExpectLetter(ref lexer, '+', "legacy stat block");
            _ = lexer.ReadNumber();
            _ = lexer.ReadNumber();
            context.ExpectLetter(ref lexer, 'd', "legacy stat block");
            _ = lexer.ReadNumber();
            context.ExpectLetter(ref lexer, '+', "legacy stat block");
            _ = lexer.ReadNumber();

            long wealth = lexer.ReadNumber() / 20;
            _ = lexer.ReadNumber(); // Experience, unused.
            int startPosition = lexer.ReadNumber();
            int defaultPosition = lexer.ReadNumber();
            int sex = lexer.ReadNumber();

            if (startPosition < Positions.Sleeping)
            {
                startPosition = Positions.Standing;
            }

            if (defaultPosition < Positions.Sleeping)
            {
                defaultPosition = Positions.Standing;
            }

            ReadOnlySpan<char> firstKeyword = Context.FirstWord(playerName);
            int race = AreaLookups.LookupRace(firstKeyword);
            OffenseFlags offense;
            ImmunityFlags immunity;
            ResistanceFlags resistance;
            VulnerabilityFlags vulnerability;
            FormFlags form;
            PartFlags parts;

            if (firstKeyword.IsEmpty || race == 0)
            {
                race = AreaLookups.HumanRace;
                offense = OffenseFlags.Dodge | OffenseFlags.Disarm | OffenseFlags.Trip | OffenseFlags.AssistVnum;
                immunity = ImmunityFlags.None;
                resistance = ResistanceFlags.None;
                vulnerability = VulnerabilityFlags.None;
                form = FormFlags.Edible | FormFlags.Sentient | FormFlags.Biped | FormFlags.Mammal;
                parts = PartFlags.Head | PartFlags.Arms | PartFlags.Legs | PartFlags.Heart | PartFlags.Brains | PartFlags.Guts;
            }
            else
            {
                RaceEntry raceEntry = AreaLookups.GetRace(race);
                offense = OffenseFlags.Dodge | OffenseFlags.Disarm | OffenseFlags.Trip | OffenseFlags.AssistRace | raceEntry.Offense;
                immunity = raceEntry.Immunity;
                resistance = raceEntry.Resistance;
                vulnerability = raceEntry.Vulnerability;
                form = raceEntry.Form;
                parts = raceEntry.Parts;
            }

            // convert_mobile in db2.c derives the modern dice and armor class.
            int type = level * level * 27 / 40;
            int number = Math.Min((type / 40) + 1, 10);
            type = Math.Max(2, type / number);
            int bonus = Math.Max(0, (level * (8 + level) * 9 / 10) - (number * type));
            DiceRoll hit = new(number, type, bonus);

            DiceRoll mana = new(level, 10, 100);

            type = level * 7 / 4;
            number = Math.Min((type / 8) + 1, 5);
            type = Math.Max(2, type / number);
            bonus = Math.Max(0, (level * 9 / 4) - (number * type));
            DiceRoll damage = new(number, type, bonus);

            // number_range(1,4) in C. A load-time random makes boot irreproducible and
            // unseedable, so the record's own vnum picks among the three types instead; the
            // spread across vnums is even, which is what the range gave.
            int damageType = (vnum % 3) switch
            {
                0 => 3,  // slash
                1 => 7,  // pound
                _ => 11, // pierce
            };

            int[] armorClass =
            [
                Context.Interpolate(level, 100, -100),
                    Context.Interpolate(level, 100, -100),
                    Context.Interpolate(level, 100, -100),
                    Context.Interpolate(level, 100, 0),
                ];

            MobileData mob = new()
            {
                Vnum = vnum,
                PlayerName = playerName,
                ShortDescription = shortDescr,
                LongDescription = longDescr,
                Description = description,
                Race = race,
                Act = (ActFlags)(act | (ulong)ActFlags.Warrior),
                AffectedBy = (AffectedBy)affected,
                ShieldedBy = ShieldFlags.None,
                Alignment = alignment,
                Group = 0,
                Level = level,
                HitRoll = 0,
                Hit = hit,
                Mana = mana,
                Damage = damage,
                DamageType = damageType,
                ArmorClass = armorClass,
                Offense = offense,
                Immunity = immunity,
                Resistance = resistance,
                Vulnerability = vulnerability,
                StartPosition = startPosition,
                DefaultPosition = defaultPosition,
                Sex = sex,
                Wealth = wealth / 100,
                Form = form,
                Parts = parts,
                Size = Context.SizeMedium,
                Material = "none",
                NewFormat = false,
            };

            context._mobiles.Add(mob);
            context._mobilesByVnum.Add(vnum, mob);
        }
    }
}
