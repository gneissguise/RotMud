using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// Covers the <c>tables.c</c> flag tables and the <c>bit.c</c> lookups the builders'
/// editors use.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class FlagTablesTests
{
    [Fact]
    public void OnlyTheMarkedTablesAreStatTables()
    {
        FlagTable[] stats =
        [
            FlagTable.Sex,
            FlagTable.DoorReset,
            FlagTable.Sector,
            FlagTable.ItemType,
            FlagTable.Apply,
            FlagTable.WearLocation,
            FlagTable.WearLocationFlag,
            FlagTable.ArmorClass,
            FlagTable.Size,
            FlagTable.Position,
            FlagTable.WeaponClass,
        ];

        foreach (FlagTable table in Enum.GetValues<FlagTable>())
        {
            Assert.Equal(stats.Contains(table), FlagTables.IsStat(table));
        }
    }

    [Fact]
    public void EveryTableCarriesAtLeastOneSettableWord()
    {
        foreach (FlagTable table in Enum.GetValues<FlagTable>())
        {
            FlagEntry[] entries = FlagTables.EntriesOf(table).ToArray();

            Assert.NotEmpty(entries);
            Assert.Contains(entries, entry => entry.Settable);
        }
    }

    [Fact]
    public void AWordResolvesToItsBitOnlyWhenSettable()
    {
        Assert.True(FlagTables.TryLookup(FlagTable.Act, "sentinel", out ulong sentinel));
        Assert.Equal(0x2UL, sentinel);

        Assert.True(FlagTables.TryLookup(FlagTable.Act, "sentinel".ToUpperInvariant(), out _));

        // npc is a table row but not settable, so the editor refuses it.
        Assert.False(FlagTables.TryLookup(FlagTable.Act, "npc", out _));
        Assert.True(FlagTables.TryGetBit(FlagTable.Act, "npc", out ulong npc));
        Assert.Equal(0x1UL, npc);

        Assert.False(FlagTables.TryLookup(FlagTable.Act, "wombat", out _));
    }

    [Fact]
    public void EveryNamedWordResolvesThroughTheSourceOrderScan()
    {
        foreach (FlagTable table in Enum.GetValues<FlagTable>())
        {
            foreach (FlagEntry entry in FlagTables.EntriesOf(table))
            {
                Assert.True(FlagTables.TryGetBit(table, entry.Name, out ulong bit), $"{table}: {entry.Name}");
                Assert.Equal(entry.Bit, bit);

                bool settable = FlagTables.TryLookup(table, entry.Name, out ulong lookupBit);

                Assert.Equal(entry.Settable, settable);
                Assert.Equal(entry.Settable ? entry.Bit : 0UL, lookupBit);
            }
        }
    }

    [Fact]
    public void AStatTableTakesOnlyItsFirstWord()
    {
        Assert.True(FlagTables.TryLookup(FlagTable.Sector, "forest", out ulong forest));

        Assert.True(FlagTables.TryParse(FlagTable.Sector, "forest", out ulong single));
        Assert.True(FlagTables.TryParse(FlagTable.Sector, "forest swamp", out ulong twoWords));

        Assert.Equal(forest, single);
        Assert.Equal(forest, twoWords);
    }

    [Fact]
    public void AFlagTableAccumulatesEveryWordItRecognises()
    {
        Assert.True(FlagTables.TryLookup(FlagTable.Act, "sentinel", out ulong sentinel));
        Assert.True(FlagTables.TryLookup(FlagTable.Act, "aggressive", out ulong aggressive));

        Assert.True(FlagTables.TryParse(FlagTable.Act, "sentinel aggressive", out ulong both));

        Assert.Equal(sentinel | aggressive, both);

        // An unknown word is skipped while the known ones still apply.
        Assert.True(FlagTables.TryParse(FlagTable.Act, "wombat sentinel", out ulong partial));
        Assert.Equal(sentinel, partial);
    }

    [Fact]
    public void ParsingAnUnknownWordReportsNoFlags()
    {
        Assert.False(FlagTables.TryParse(FlagTable.Act, "wombat", out ulong bits));
        Assert.Equal(0UL, bits);

        Assert.False(FlagTables.TryParse(FlagTable.Act, "   ", out _));
    }

    [Fact]
    public void FormattingAStatTablePrintsTheSingleMatchingName()
    {
        Assert.True(FlagTables.TryLookup(FlagTable.Sector, "forest", out ulong forest));

        Assert.Equal("forest", FlagTables.Format(FlagTable.Sector, forest));
        Assert.Equal("none", FlagTables.Format(FlagTable.Sector, 0x4000_0000_0000_0000UL));
    }

    [Fact]
    public void FormattingAFlagTableJoinsEverySetBit()
    {
        Assert.True(FlagTables.TryLookup(FlagTable.Act, "sentinel", out ulong sentinel));
        Assert.True(FlagTables.TryLookup(FlagTable.Act, "aggressive", out ulong aggressive));

        Assert.Equal("sentinel aggressive", FlagTables.Format(FlagTable.Act, sentinel | aggressive));
        Assert.Equal("none", FlagTables.Format(FlagTable.Act, 0));
    }

    [Fact]
    public void FormattingKeepsNonSettableBitsBecauseTheSourceDoesNotFilter()
    {
        Assert.True(FlagTables.TryGetBit(FlagTable.Act, "npc", out ulong npc));

        Assert.Equal("npc", FlagTables.Format(FlagTable.Act, npc));
    }

    [Fact]
    public void TheTwoLetterRowsAliasTwoBitsExactlyAsTheFileReaderDoes()
    {
        // act_flags "healer" is the token aa, which flag_convert sums to bits 26 and 27.
        Assert.True(FlagTables.TryLookup(FlagTable.Act, "healer", out ulong healer));

        Assert.Equal(FlagParser.Parse("aa"), healer);
        Assert.Equal(1UL << 27, healer);
    }

    [Fact]
    public void EveryNamedWordRoundTripsThroughTheFormatter()
    {
        foreach (FlagTable table in Enum.GetValues<FlagTable>())
        {
            if (FlagTables.IsStat(table))
            {
                continue;
            }

            foreach (FlagEntry entry in FlagTables.EntriesOf(table))
            {
                if (entry.Bit == 0)
                {
                    continue;
                }

                Assert.Contains(entry.Name, FlagTables.Format(table, entry.Bit), StringComparison.Ordinal);
            }
        }
    }
}
