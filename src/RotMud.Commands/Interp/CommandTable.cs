using RotMud.Commands.Combat;
using RotMud.Commands.Commerce;
using RotMud.Commands.Comm;
using RotMud.Commands.MobCmds;
using RotMud.Commands.Money;
using RotMud.Commands.Olc;
using RotMud.Commands.Spells;
using RotMud.Commands.Verbs;
using RotMud.Commands.World;
using RotMud.Core.Domain;

namespace RotMud.Commands.Interp;

/// <summary>
/// The ordered command table, a row-for-row port of <c>cmd_table</c> in
/// <c>interp.c:73-454</c>.
/// </summary>
/// <remarks>
/// <para>
/// Order is the contract. Resolution is first match wins, so moving a row changes
/// abbreviations: <c>s</c> reaches <c>south</c> because the movement block comes
/// first, <c>k</c> reaches <c>kill</c> because it precedes <c>kick</c>, and
/// <c>go</c> and <c>qui</c> are unreachable by their own names because
/// <c>group</c> and <c>quiet</c> appear earlier. Never sort this array.
/// </para>
/// <para>
/// Every row carries a handler: the last placeholder was bound with <c>mpedit</c>, so the table no
/// longer needs the interpreter's "not available yet" answer. Rows are grouped by the C section
/// comments so a reviewer can diff blocks.
/// </para>
/// </remarks>
public static class CommandTable
{
    private const CommandLog LogAlways = CommandLog.Always;
    private const CommandLog LogNever = CommandLog.Never;

    /// <summary>
    /// Builds one table row, defaulting the columns that most rows share so a reviewer sees only
    /// what a row changes: open to everyone, logged normally, and listed.
    /// </summary>
    /// <param name="name">Command word.</param>
    /// <param name="handler">Implementation for the row.</param>
    /// <param name="position">Minimum <c>POS_*</c> value.</param>
    /// <param name="level">Minimum trusted level; zero for everyone.</param>
    /// <param name="tier">Tier gate; one for everyone.</param>
    /// <param name="log">Logging policy.</param>
    /// <param name="show">Whether the listing commands show it.</param>
    /// <returns>The row.</returns>
    private static CommandDef Row(
        string name,
        CommandHandler handler,
        int position,
        int level = 0,
        int tier = 1,
        CommandLog log = CommandLog.Normal,
        bool show = true) =>
        new(name, handler, position, level, tier, log, show);

    private static readonly CommandDef[] Table =
    [
        // Common movement commands.
        Row("north", MovementCommands.North, Positions.Standing, log: LogNever, show: false),
        Row("east", MovementCommands.East, Positions.Standing, log: LogNever, show: false),
        Row("south", MovementCommands.South, Positions.Standing, log: LogNever, show: false),
        Row("west", MovementCommands.West, Positions.Standing, log: LogNever, show: false),
        Row("up", MovementCommands.Up, Positions.Standing, log: LogNever, show: false),
        Row("down", MovementCommands.Down, Positions.Standing, log: LogNever, show: false),
        // Common other commands. Placed here so one and two letter abbreviations work.
        Row("at", ImmortalTravelCommands.At, Positions.Dead, level: 104),
        Row("cast", CastCommand.Execute, Positions.Fighting),
        Row("buy", ShopCommands.Buy, Positions.Resting),
        Row("channels", CommSettingCommands.Channels, Positions.Dead),
        Row("exits", RoomInfoCommands.Exits, Positions.Resting),
        Row("get", GetCommand.Execute, Positions.Resting),
        Row("goto", ImmortalTravelCommands.Goto, Positions.Dead, level: 102),
        Row("group", GroupCommands.Group, Positions.Sleeping),
        Row("guild", ClanCommands.Guild, Positions.Dead, level: 108, log: LogAlways),
        Row("hit", KillCommand.Execute, Positions.Fighting, show: false),
        Row("inventory", InventoryCommand.Execute, Positions.Dead),
        Row("kill", KillCommand.Execute, Positions.Fighting),
        Row("look", LookCommand.Execute, Positions.Resting),
        Row("clan", ClanCommands.ClanTalk, Positions.Sleeping),
        Row("music", ChannelCommands.MusicChannel, Positions.Sleeping),
        Row("mock", MockCommand.Execute, Positions.Resting),
        Row("order", GroupCommands.Order, Positions.Resting),
        Row("practice", PracticeCommand.Execute, Positions.Sleeping),
        Row("rest", PositionCommands.Rest, Positions.Sleeping),
        Row("sit", PositionCommands.Sit, Positions.Sleeping),
        Row("sockets", SocketsCommand.Execute, Positions.Dead, level: 102),
        Row("stand", PositionCommands.Stand, Positions.Sleeping),
        Row("tell", TellCommand.Execute, Positions.Sleeping),
        Row("unlock", DoorCommands.Unlock, Positions.Resting),
        Row("wield", WearCommand.Execute, Positions.Resting),
        Row("wizhelp", InformationCommands.WizardHelp, Positions.Dead, tier: 2),
        // Informational commands.
        Row("affects", AffectsCommand.Execute, Positions.Dead),
        Row("areas", InformationCommands.Areas, Positions.Dead),
        Row("bug", NoteCommands.Bug, Positions.Dead),
        Row("changes", NoteCommands.Changes, Positions.Dead),
        Row("commands", InformationCommands.Commands, Positions.Dead),
        Row("compare", CompareCommand.Execute, Positions.Resting),
        Row("consider", ConsiderCommand.Execute, Positions.Resting),
        Row("count", InformationCommands.Count, Positions.Sleeping),
        Row("credits", CreditsCommand.Execute, Positions.Dead),
        Row("equipment", EquipmentCommand.Execute, Positions.Dead),
        Row("examine", InspectCommands.Examine, Positions.Resting),
        Row("?", HelpCommand.Execute, Positions.Dead, show: false),
        Row("help", HelpCommand.Execute, Positions.Dead),
        Row("idea", NoteCommands.Idea, Positions.Dead),
        Row("info", TrainingCommands.Groups, Positions.Sleeping),
        Row("motd", InformationCommands.Motd, Positions.Dead),
        Row("news", NoteCommands.News, Positions.Dead),
        Row("peek", AwarenessCommands.Peek, Positions.Standing),
        Row("read", InspectCommands.Read, Positions.Resting),
        Row("report", GroupCommands.Report, Positions.Resting),
        Row("rules", InformationCommands.Rules, Positions.Dead),
        Row("score", ScoreCommand.Execute, Positions.Dead),
        Row("scan", RoomInfoCommands.Scan, Positions.Resting),
        Row("skills", SkillsCommand.Execute, Positions.Dead),
        Row("socials", CharacterInfoCommands.Socials, Positions.Dead),
        Row("show", ToggleCommands.Show, Positions.Dead),
        Row("spells", CharacterInfoCommands.Spells, Positions.Dead),
        Row("story", InformationCommands.Story, Positions.Dead),
        Row("time", TimeCommand.Execute, Positions.Dead),
        Row("typo", NoteCommands.Typo, Positions.Dead),
        Row("weather", WeatherCommand.Execute, Positions.Resting),
        Row("who", WhoCommand.Execute, Positions.Dead),
        Row("whois", InformationCommands.WhoIs, Positions.Dead),
        Row("wizlist", StaffRecordCommands.WizList, Positions.Dead),
        Row("worth", CharacterInfoCommands.Worth, Positions.Sleeping),
        // Configuration commands.
        Row("alia", PreferenceCommands.AliasAbbreviated, Positions.Dead, show: false),
        Row("alias", PreferenceCommands.Alias, Positions.Dead),
        Row("autolist", ToggleCommands.AutoList, Positions.Dead),
        Row("autoassist", ToggleCommands.AutoAssist, Positions.Dead),
        Row("autoexit", ToggleCommands.AutoExit, Positions.Dead),
        Row("autogold", ToggleCommands.AutoGold, Positions.Dead),
        Row("autoloot", ToggleCommands.AutoLoot, Positions.Dead),
        Row("autosac", ToggleCommands.AutoSac, Positions.Dead),
        Row("autosplit", ToggleCommands.AutoSplit, Positions.Dead),
        Row("autostore", ToggleCommands.AutoStore, Positions.Dead),
        Row("autopeek", ToggleCommands.AutoPeek, Positions.Dead),
        Row("brief", ToggleCommands.Brief, Positions.Dead),
        Row("colour", ColourCommands.Execute, Positions.Dead),
        Row("color", ColourCommands.Execute, Positions.Dead),
        Row("combine", ToggleCommands.Combine, Positions.Dead),
        Row("compact", ToggleCommands.Compact, Positions.Dead),
        Row("description", PreferenceCommands.Description, Positions.Dead),
        Row("long", ToggleCommands.Long, Positions.Dead),
        Row("nofollow", GroupCommands.NoFollow, Positions.Dead),
        Row("noloot", ToggleCommands.NoLoot, Positions.Dead),
        Row("nosummon", PreferenceCommands.NoSummon, Positions.Dead),
        Row("notran", PreferenceCommands.NoTran, Positions.Dead),
        Row("outfit", OutfitCommand.Execute, Positions.Resting),
        Row("password", PreferenceCommands.Password, Positions.Dead, log: LogNever),
        Row("prompt", ToggleCommands.Prompt, Positions.Dead),
        Row("scroll", PreferenceCommands.Scroll, Positions.Dead),
        Row("title", PreferenceCommands.Title, Positions.Dead),
        Row("unalias", PreferenceCommands.Unalias, Positions.Dead),
        Row("wimpy", WimpyCommand.Execute, Positions.Dead),
        // Communication commands.
        Row("afk", CommSettingCommands.Afk, Positions.Sleeping),
        Row("answer", ChannelCommands.AnswerChannel, Positions.Sleeping),
        Row("ansi", ColourCommands.Execute, Positions.Sleeping),
        Row("deaf", CommSettingCommands.Deaf, Positions.Dead),
        Row("emote", SpeakCommands.Emote, Positions.Resting),
        Row("pmote", EmoteCommands.Pmote, Positions.Resting),
        Row(".", ChannelCommands.GossipChannel, Positions.Sleeping, show: false),
        Row("gossip", ChannelCommands.GossipChannel, Positions.Sleeping),
        Row("=", ClanCommands.ClanGossip, Positions.Sleeping, show: false),
        Row("cgossip", ClanCommands.ClanGossip, Positions.Sleeping),
        Row("-", ChannelCommands.QuestChannel, Positions.Sleeping, show: false),
        Row("qgossip", ChannelCommands.QuestChannel, Positions.Sleeping),
        Row(",", SpeakCommands.Emote, Positions.Resting, show: false),
        Row("grats", ChannelCommands.GratsChannel, Positions.Sleeping),
        Row("gtell", GroupTellCommand.Execute, Positions.Dead),
        Row(";", GroupTellCommand.Execute, Positions.Dead, show: false),
        Row("note", NoteCommands.Note, Positions.Sleeping),
        Row("pose", EmoteCommands.Pose, Positions.Resting),
        Row("quest", UtilityCommands.Quest, Positions.Sleeping),
        Row("ask", ChannelCommands.AskChannel, Positions.Sleeping),
        Row("quote", ChannelCommands.QuoteChannel, Positions.Sleeping),
        Row("quiet", CommSettingCommands.Quiet, Positions.Sleeping),
        Row("reply", TellCommand.Reply, Positions.Sleeping),
        Row("replay", CommSettingCommands.Replay, Positions.Sleeping),
        Row("say", SayCommand.Execute, Positions.Resting),
        Row("'", SayCommand.Execute, Positions.Resting, show: false),
        Row("shout", SpeakCommands.Shout, Positions.Resting, level: 3),
        Row("unread", NoteCommands.Unread, Positions.Sleeping),
        Row("weddings", NoteCommands.Weddings, Positions.Sleeping),
        Row("yell", SpeakCommands.Yell, Positions.Resting),
        // Object manipulation commands.
        Row("brandish", ItemCastCommands.Brandish, Positions.Resting),
        Row("close", DoorCommands.Close, Positions.Resting),
        Row("drink", ConsumeCommands.Drink, Positions.Resting),
        Row("drop", DropCommand.Execute, Positions.Resting),
        Row("eat", ConsumeCommands.Eat, Positions.Resting),
        Row("envenom", OffhandCommands.Envenom, Positions.Resting),
        Row("fill", LiquidCommands.Fill, Positions.Resting),
        Row("give", GiveCommand.Execute, Positions.Resting),
        Row("heal", ServiceCommands.Heal, Positions.Resting),
        Row("repent", ServiceCommands.Repent, Positions.Resting),
        Row("curse", ServiceCommands.Curse, Positions.Resting),
        Row("hold", WearCommand.Execute, Positions.Resting),
        Row("list", ShopCommands.List, Positions.Resting),
        Row("lock", DoorCommands.Lock, Positions.Resting),
        Row("open", DoorCommands.Open, Positions.Resting),
        Row("pick", DoorCommands.Pick, Positions.Resting),
        Row("pour", LiquidCommands.Pour, Positions.Resting),
        Row("put", PutCommand.Execute, Positions.Resting),
        Row("quaff", ConsumeCommands.Quaff, Positions.Resting),
        Row("recite", ItemCastCommands.Recite, Positions.Resting),
        Row("remove", RemoveCommand.Execute, Positions.Resting),
        Row("sell", ShopCommands.Sell, Positions.Resting),
        Row("second", OffhandCommands.Second, Positions.Resting),
        Row("take", GetCommand.Execute, Positions.Resting),
        Row("sacrifice", SacrificeCommand.Execute, Positions.Resting),
        Row("junk", SacrificeCommand.Execute, Positions.Resting, show: false),
        Row("tap", SacrificeCommand.Execute, Positions.Resting, show: false),
        Row("value", ShopCommands.Value, Positions.Resting),
        Row("wear", WearCommand.Execute, Positions.Resting),
        Row("zap", ItemCastCommands.Zap, Positions.Resting),
        // Combat commands.
        Row("backstab", SkillCommands.Backstab, Positions.Fighting),
        Row("bash", SkillCommands.Bash, Positions.Fighting),
        Row("bs", SkillCommands.Backstab, Positions.Fighting, show: false),
        Row("berserk", SkillCommands.Berserk, Positions.Fighting),
        Row("circle", SkillCommands.Circle, Positions.Fighting),
        Row("feed", SkillCommands.Feed, Positions.Fighting),
        Row("dirt", SkillCommands.Dirt, Positions.Fighting),
        Row("disarm", SkillCommands.Disarm, Positions.Fighting),
        Row("flee", FleeCommand.Execute, Positions.Fighting),
        Row("gouge", SkillCommands.Gouge, Positions.Fighting),
        Row("kick", SkillCommands.Kick, Positions.Fighting),
        Row("murde", MurderCommand.Refuse, Positions.Fighting, show: false),
        Row("murder", MurderCommand.Execute, Positions.Fighting),
        Row("rescue", SkillCommands.Rescue, Positions.Fighting, show: false),
        Row("surrender", UtilityCommands.Surrender, Positions.Fighting),
        Row("trip", SkillCommands.Trip, Positions.Fighting),
        // Mob command interpreter, placed here for a faster scan.
        Row("mob", MobInterpreter.Execute, Positions.Dead, tier: 2, show: false),
        // Miscellaneous commands.
        Row("enter", EnterCommand.Execute, Positions.Standing),
        Row("follow", GroupCommands.Follow, Positions.Resting),
        Row("gain", TrainingCommands.Gain, Positions.Standing),
        Row("go", EnterCommand.Execute, Positions.Standing, show: false),
        Row("groups", TrainingCommands.Groups, Positions.Sleeping),
        Row("hide", StealthCommands.Hide, Positions.Resting),
        Row("member", ClanCommands.Member, Positions.Resting),
        Row("play", PlayCommand.Execute, Positions.Resting),
        Row("qui", UtilityCommands.QuitAbbreviated, Positions.Dead, show: false),
        Row("quit", QuitCommand.Execute, Positions.Dead),
        Row("recall", RecallCommand.Execute, Positions.Fighting),
        Row("/", RecallCommand.Execute, Positions.Fighting, show: false),
        Row("rent", UtilityCommands.Rent, Positions.Dead, show: false),
        Row("save", SaveCommand.Execute, Positions.Dead),
        Row("sleep", PositionCommands.Sleep, Positions.Sleeping),
        Row("sneak", StealthCommands.Sneak, Positions.Standing),
        Row("split", SplitCommand.Execute, Positions.Resting),
        Row("steal", StealthCommands.Steal, Positions.Standing),
        Row("train", TrainCommand.Execute, Positions.Resting),
        Row("track", AwarenessCommands.Track, Positions.Standing),
        Row("visible", StealthCommands.Visible, Positions.Sleeping),
        Row("wake", PositionCommands.Wake, Positions.Sleeping),
        Row("where", CharacterInfoCommands.Where, Positions.Resting),
        Row("donate", DonationCommands.Donate, Positions.Standing, level: 5),
        Row("cdonate", DonationCommands.ClanDonate, Positions.Standing, level: 5),
        Row("class", TrainingCommands.Class, Positions.Sleeping),
        Row("forge", PreferenceCommands.ForgetAbbreviated, Positions.Sleeping, show: false),
        Row("forget", PreferenceCommands.Forget, Positions.Sleeping),
        Row("remembe", PreferenceCommands.RememberAbbreviated, Positions.Sleeping, show: false),
        Row("remember", PreferenceCommands.Remember, Positions.Sleeping),
        Row("voodoo", VoodooCommands.Execute, Positions.Standing, level: 20),
        // Immortal commands.
        Row("advance", AdvanceCommand.Execute, Positions.Dead, level: 110, log: LogAlways),
        Row("dump", StaffInspectionCommands.Dump, Positions.Dead, level: 110, log: LogAlways, show: false),
        Row("trust", StaffRecordCommands.Trust, Positions.Dead, level: 110, log: LogAlways),
        Row("violate", StaffPunishmentCommands.Violate, Positions.Dead, level: 110, log: LogAlways),
        Row("allow", BanCommands.Allow, Positions.Dead, level: 108, log: LogAlways),
        Row("ban", BanCommands.Ban, Positions.Dead, level: 108, log: LogAlways),
        Row("deny", BanCommands.Deny, Positions.Dead, level: 109, log: LogAlways),
        Row("disconnect", StaffControlCommands.Disconnect, Positions.Dead, level: 107, log: LogAlways),
        Row("dupe", StaffRecordCommands.Dupe, Positions.Dead, level: 109),
        Row("finger", StaffRecordCommands.Finger, Positions.Dead),
        Row("flag", StaffFlagCommands.Flag, Positions.Dead, level: 108, log: LogAlways),
        Row("freeze", StaffPunishmentCommands.Freeze, Positions.Dead, level: 106, log: LogAlways),
        Row("permban", BanCommands.PermBan, Positions.Dead, level: 109, log: LogAlways),
        Row("protect", StaffToggleCommands.Protect, Positions.Dead, level: 109, log: LogAlways),
        Row("reboo", ServerControlCommands.RebootSpelled, Positions.Dead, level: 109, show: false),
        Row("reboot", ServerControlCommands.Reboot, Positions.Dead, level: 109, log: LogAlways),
        Row("set", StaffSetCommands.Set, Positions.Dead, level: 108),
        Row("shutdow", ServerControlCommands.ShutdownSpelled, Positions.Dead, level: 110, show: false),
        Row("shutdown", ServerControlCommands.Shutdown, Positions.Dead, level: 110, log: LogAlways),
        Row("wedpost", StaffRecordCommands.Wedpost, Positions.Dead, level: 110),
        Row("wizlock", ServerControlCommands.WizLock, Positions.Dead, level: 108, log: LogAlways),
        Row("force", StaffControlCommands.Force, Positions.Dead, level: 103),
        Row("load", StaffWorldCommands.Load, Positions.Dead, level: 104),
        Row("newlock", ServerControlCommands.NewLock, Positions.Dead, level: 109, log: LogAlways),
        Row("nochannels", StaffToggleCommands.NoChannels, Positions.Dead, level: 104, log: LogAlways),
        Row("noemote", StaffToggleCommands.NoEmote, Positions.Dead, level: 105, log: LogAlways),
        Row("noclan", ClanCommands.NoClan, Positions.Dead, level: 107, log: LogAlways),
        Row("norestore", StaffToggleCommands.NoRestore, Positions.Dead, level: 107, log: LogAlways),
        Row("noshout", StaffToggleCommands.NoShout, Positions.Dead, level: 104, log: LogAlways),
        Row("notell", StaffToggleCommands.NoTell, Positions.Dead, level: 105, log: LogAlways),
        Row("notitle", StaffToggleCommands.NoTitle, Positions.Dead, level: 107, log: LogAlways),
        Row("pack", StaffWorldCommands.Pack, Positions.Dead, tier: 2),
        Row("pecho", StaffChannelCommands.PersonalEcho, Positions.Dead, level: 105),
        Row("purge", StaffWorldCommands.Purge, Positions.Dead, level: 102),
        Row("restore", StaffWorldCommands.Restore, Positions.Dead, level: 106),
        Row("sla", StaffPunishmentCommands.SlayShort, Positions.Dead, level: 107, show: false),
        Row("slay", StaffPunishmentCommands.Slay, Positions.Dead, level: 107),
        Row("teleport", ImmortalTravelCommands.Transfer, Positions.Dead, level: 104),
        Row("transfer", ImmortalTravelCommands.Transfer, Positions.Dead, level: 104),
        Row("corner", StaffPunishmentCommands.Corner, Positions.Dead, level: 102, log: LogAlways),
        Row("twit", StaffPunishmentCommands.Twit, Positions.Dead, level: 103),
        Row("pardon", StaffPunishmentCommands.Pardon, Positions.Dead, level: 103),
        Row("poofin", ImmortalTravelCommands.PoofIn, Positions.Dead, level: 102),
        Row("poofout", ImmortalTravelCommands.PoofOut, Positions.Dead, level: 102),
        Row("gecho", StaffChannelCommands.GlobalEcho, Positions.Dead, level: 106),
        Row("ghost", StaffToggleCommands.Ghost, Positions.Dead, level: 102),
        Row("holylight", StaffToggleCommands.Holylight, Positions.Dead, level: 102),
        Row("incognito", StaffToggleCommands.Incognito, Positions.Dead, level: 102),
        Row("invis", StaffToggleCommands.Invis, Positions.Dead, level: 102, show: false),
        Row("log", StaffControlCommands.Log, Positions.Dead, level: 109, log: LogAlways),
        Row("memory", StaffInspectionCommands.Memory, Positions.Dead, level: 102),
        Row("mwhere", StaffInspectionCommands.MWhere, Positions.Dead, level: 102),
        Row("owhere", StaffInspectionCommands.OWhere, Positions.Dead, level: 102),
        Row("peace", StaffPunishmentCommands.Peace, Positions.Dead, level: 104),
        Row("allpeace", StaffPunishmentCommands.AllPeace, Positions.Dead, level: 109),
        Row("penalty", NoteCommands.Penalty, Positions.Dead, level: 102),
        Row("echo", StaffChannelCommands.LocalEcho, Positions.Dead, level: 102),
        Row("return", StaffControlCommands.Return, Positions.Dead, level: 103),
        Row("snoop", StaffControlCommands.Snoop, Positions.Dead, level: 106, log: LogAlways),
        Row("stat", StaffInspectionCommands.Stat, Positions.Dead, level: 102),
        Row("string", StaffInspectionCommands.String, Positions.Dead, level: 104),
        Row("switch", StaffControlCommands.Switch, Positions.Dead, level: 103),
        Row("wizinvis", StaffToggleCommands.Invis, Positions.Dead, level: 102),
        Row("wecho", StaffChannelCommands.WarnEcho, Positions.Dead, level: 110),
        Row("vnum", StaffWorldCommands.Vnum, Positions.Dead, level: 102),
        Row("zecho", StaffChannelCommands.ZoneEcho, Positions.Dead, level: 106),
        Row("clead", ClanCommands.ClanLead, Positions.Dead, level: 109),
        Row("clone", StaffWorldCommands.Clone, Positions.Dead, level: 104),
        Row("wiznet", StaffChannelCommands.Wiznet, Positions.Dead, tier: 2),
        Row("immtalk", ImmTalkCommand.Execute, Positions.Dead, level: 102),
        Row("imotd", InformationCommands.ImmortalMotd, Positions.Dead, level: 102),
        Row(":", ImmTalkCommand.Execute, Positions.Dead, level: 102, show: false),
        Row("smote", EmoteCommands.Smote, Positions.Dead, level: 102),
        Row("prefi", PreferenceCommands.PrefixAbbreviated, Positions.Dead, level: 102, show: false),
        Row("prefix", PreferenceCommands.Prefix, Positions.Dead, level: 102),
        Row("mpoint", QuestItemCommands.QuestPoint, Positions.Dead, level: 102),
        Row("mquest", QuestItemCommands.QuestItem, Positions.Dead, level: 102),
        Row("randclan", StaffRecordCommands.RandClan, Positions.Dead, level: 110),
        Row("sign", NoteCommands.Sign, Positions.Dead, level: 102),
        Row("immkiss", StaffPunishmentCommands.ImmKiss, Positions.Dead, level: 106),
        Row("squire", StaffRecordCommands.Squire, Positions.Dead, level: 110, log: LogAlways),
        Row("knight", StaffRecordCommands.Knight, Positions.Dead, level: 110, log: LogAlways),
        Row("recover", StaffPunishmentCommands.Recover, Positions.Dead, level: 102),
        Row("gset", ImmortalTravelCommands.GSet, Positions.Dead, level: 102),
        Row("wizslap", StaffPunishmentCommands.WizSlap, Positions.Dead, level: 105),
        Row("wipe", StaffWorldCommands.Wipe, Positions.Dead, level: 109, log: LogAlways),
        Row("mpdump", MobStatements.Dump, Positions.Dead, level: 102, log: LogNever),
        Row("mpstat", MobStatements.Stat, Positions.Dead, level: 102, log: LogNever),
        // OLC. The C rows supply six initializers, so tier, log, and show come
        // from zero fill except for the explicit LOG_NORMAL log column.
        Row("edit", OlcCommand.Edit, Positions.Dead, tier: 0, log: LogAlways, show: false),
        Row("asave", SaveCommands.Save, Positions.Dead, tier: 0, log: LogAlways, show: false),
        Row("alist", SaveCommands.ListAreas, Positions.Dead, tier: 0, log: LogAlways, show: false),
        Row("resets", SaveCommands.Resets, Positions.Dead, tier: 0, log: LogAlways, show: false),
        Row("redit", OlcCommand.Room, Positions.Dead, tier: 0, log: LogAlways, show: false),
        Row("medit", OlcCommand.Mobile, Positions.Dead, tier: 0, log: LogAlways, show: false),
        Row("aedit", OlcCommand.Area, Positions.Dead, tier: 0, log: LogAlways, show: false),
        Row("oedit", OlcCommand.Object, Positions.Dead, tier: 0, log: LogAlways, show: false),
        Row("mpedit", MpEditor.Execute, Positions.Dead, tier: 0, log: LogAlways, show: false),
        // Commands needed last on the list.
        Row("restring", RecordCommands.Restring, Positions.Standing),
        Row("delet", RecordCommands.DeleteShort, Positions.Dead, show: false),
        Row("delete", RecordCommands.Delete, Positions.Standing),
        Row("rerol", RecordCommands.RerollShort, Positions.Dead, tier: 2, show: false),
        Row("reroll", RecordCommands.Reroll, Positions.Standing, tier: 2),
        // Port additions, after every source row so no abbreviation above moves: nothing in
        // cmd_table starts with `ev`, so `ev` reaches this and `e`, `ex`, and `exa` still reach
        // east, exits, and examine. Nothing starts with `remor`, so `rem` and `remo` still reach
        // remove while the full remort word reaches the new row.
        Row("eval", EvalCommand.Eval, Positions.Dead, level: Levels.HighImmortal, log: LogAlways),
        Row("remort", RemortCommand.Execute, Positions.Dead, level: Levels.Immortal, log: LogAlways),
    ];

    private static readonly int[] BucketIndices;
    private static readonly int[] BucketStarts;

    static CommandTable()
    {
        BucketStarts = new int[BucketCount + 1];

        foreach (CommandDef entry in Table)
        {
            BucketStarts[BucketOf(entry.Name[0]) + 1]++;
        }

        for (int bucket = 0; bucket < BucketCount; bucket++)
        {
            BucketStarts[bucket + 1] += BucketStarts[bucket];
        }

        BucketIndices = new int[Table.Length];
        Span<int> cursor = stackalloc int[BucketCount];
        BucketStarts.AsSpan(0, BucketCount).CopyTo(cursor);

        for (int index = 0; index < Table.Length; index++)
        {
            int bucket = BucketOf(Table[index].Name[0]);
            BucketIndices[cursor[bucket]++] = index;
        }
    }

    /// <summary>Number of first-character buckets: <c>a</c> to <c>z</c> plus punctuation.</summary>
    private const int BucketCount = 27;

    /// <summary>Every row, in table order.</summary>
    public static ReadOnlySpan<CommandDef> Entries => Table;

    /// <summary>
    /// Resolves a command word the way the <c>interpret</c> scan does: first
    /// character, then case-insensitive prefix, then level and tier gating, first
    /// match wins.
    /// </summary>
    /// <param name="command">Command word as typed, already trimmed of whitespace.</param>
    /// <param name="trust">Trusted level from <see cref="TrustResolver"/>.</param>
    /// <param name="characterClass">Class index, used by the tier gate.</param>
    /// <param name="level">Character level, used by the tier gate.</param>
    /// <param name="entry">Resolved row when the method returns <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when a row matched every gate.</returns>
    public static bool TryResolve(
        ReadOnlySpan<char> command,
        int trust,
        int characterClass,
        int level,
        out CommandDef entry)
    {
        entry = default;

        if (command.IsEmpty)
        {
            return false;
        }

        int bucket = BucketOf(command[0]);
        int start = BucketStarts[bucket];
        int end = BucketStarts[bucket + 1];

        for (int slot = start; slot < end; slot++)
        {
            ref readonly CommandDef candidate = ref Table[BucketIndices[slot]];

            if (candidate.Level <= trust
                && candidate.Name.AsSpan().StartsWith(command, StringComparison.OrdinalIgnoreCase)
                && AllowsTier(candidate, characterClass, level))
            {
                entry = candidate;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The <c>tier</c> gate: tier 1 is open to everyone, anything else needs a
    /// class at or above <see cref="Levels.TierClassMinimum"/> or a hero level.
    /// </summary>
    /// <param name="entry">Row being tested.</param>
    /// <param name="characterClass">Class index of the character.</param>
    /// <param name="level">Level of the character.</param>
    /// <returns><see langword="true"/> when the row may run.</returns>
    public static bool AllowsTier(in CommandDef entry, int characterClass, int level) =>
        entry.Tier == 1
        || characterClass >= Levels.TierClassMinimum
        || level >= Levels.Hero;

    /// <summary>Maps a first character to its bucket, treating anything non-alphabetic as punctuation.</summary>
    private static int BucketOf(char value) =>
        (uint)((value | 0x20) - 'a') <= 'z' - 'a' ? (value | 0x20) - 'a' : BucketCount - 1;
}
