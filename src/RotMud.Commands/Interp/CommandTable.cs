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
/// Rows whose behaviour has not been ported yet keep a null
/// <see cref="CommandDef.Handler"/>, which lets the table stay faithful while
/// the interpreter reports the gap instead of pretending the word is unknown.
/// Rows are grouped by the C section comments so a reviewer can diff blocks.
/// </para>
/// </remarks>
public static class CommandTable
{
    private const CommandLog LogNormal = CommandLog.Normal;
    private const CommandLog LogAlways = CommandLog.Always;
    private const CommandLog LogNever = CommandLog.Never;

    private static readonly CommandDef[] Table =
    [
        // Common movement commands.
        new("north", MovementCommands.North, Positions.Standing, 0, 1, LogNever, false),
        new("east", MovementCommands.East, Positions.Standing, 0, 1, LogNever, false),
        new("south", MovementCommands.South, Positions.Standing, 0, 1, LogNever, false),
        new("west", MovementCommands.West, Positions.Standing, 0, 1, LogNever, false),
        new("up", MovementCommands.Up, Positions.Standing, 0, 1, LogNever, false),
        new("down", MovementCommands.Down, Positions.Standing, 0, 1, LogNever, false),

        // Common other commands. Placed here so one and two letter abbreviations work.
        new("at", ImmortalTravelCommands.At, Positions.Dead, 104, 1, LogNormal, true),
        new("cast", CastCommand.Execute, Positions.Fighting, 0, 1, LogNormal, true),
        new("buy", ShopCommands.Buy, Positions.Resting, 0, 1, LogNormal, true),
        new("channels", CommSettingCommands.Channels, Positions.Dead, 0, 1, LogNormal, true),
        new("exits", RoomInfoCommands.Exits, Positions.Resting, 0, 1, LogNormal, true),
        new("get", GetCommand.Execute, Positions.Resting, 0, 1, LogNormal, true),
        new("goto", ImmortalTravelCommands.Goto, Positions.Dead, 102, 1, LogNormal, true),
        new("group", GroupCommands.Group, Positions.Sleeping, 0, 1, LogNormal, true),
        new("guild", ClanCommands.Guild, Positions.Dead, 108, 1, LogAlways, true),
        new("hit", KillCommand.Execute, Positions.Fighting, 0, 1, LogNormal, false),
        new("inventory", InventoryCommand.Execute, Positions.Dead, 0, 1, LogNormal, true),
        new("kill", KillCommand.Execute, Positions.Fighting, 0, 1, LogNormal, true),
        new("look", LookCommand.Execute, Positions.Resting, 0, 1, LogNormal, true),
        new("clan", ClanCommands.ClanTalk, Positions.Sleeping, 0, 1, LogNormal, true),
        new("music", ChannelCommands.MusicChannel, Positions.Sleeping, 0, 1, LogNormal, true),
        new("mock", MockCommand.Execute, Positions.Resting, 0, 1, LogNormal, true),
        new("order", GroupCommands.Order, Positions.Resting, 0, 1, LogNormal, true),
        new("practice", PracticeCommand.Execute, Positions.Sleeping, 0, 1, LogNormal, true),
        new("rest", PositionCommands.Rest, Positions.Sleeping, 0, 1, LogNormal, true),
        new("sit", PositionCommands.Sit, Positions.Sleeping, 0, 1, LogNormal, true),
        new("sockets", SocketsCommand.Execute, Positions.Dead, 102, 1, LogNormal, true),
        new("stand", PositionCommands.Stand, Positions.Sleeping, 0, 1, LogNormal, true),
        new("tell", TellCommand.Execute, Positions.Sleeping, 0, 1, LogNormal, true),
        new("unlock", DoorCommands.Unlock, Positions.Resting, 0, 1, LogNormal, true),
        new("wield", WearCommand.Execute, Positions.Resting, 0, 1, LogNormal, true),
        new("wizhelp", InformationCommands.WizardHelp, Positions.Dead, 0, 2, LogNormal, true),

        // Informational commands.
        new("affects", AffectsCommand.Execute, Positions.Dead, 0, 1, LogNormal, true),
        new("areas", InformationCommands.Areas, Positions.Dead, 0, 1, LogNormal, true),
        new("bug", NoteCommands.Bug, Positions.Dead, 0, 1, LogNormal, true),
        new("changes", NoteCommands.Changes, Positions.Dead, 0, 1, LogNormal, true),
        new("commands", InformationCommands.Commands, Positions.Dead, 0, 1, LogNormal, true),
        new("compare", CompareCommand.Execute, Positions.Resting, 0, 1, LogNormal, true),
        new("consider", ConsiderCommand.Execute, Positions.Resting, 0, 1, LogNormal, true),
        new("count", InformationCommands.Count, Positions.Sleeping, 0, 1, LogNormal, true),
        new("credits", CreditsCommand.Execute, Positions.Dead, 0, 1, LogNormal, true),
        new("equipment", EquipmentCommand.Execute, Positions.Dead, 0, 1, LogNormal, true),
        new("examine", InspectCommands.Examine, Positions.Resting, 0, 1, LogNormal, true),
        new("?", HelpCommand.Execute, Positions.Dead, 0, 1, LogNormal, false),
        new("help", HelpCommand.Execute, Positions.Dead, 0, 1, LogNormal, true),
        new("idea", NoteCommands.Idea, Positions.Dead, 0, 1, LogNormal, true),
        new("info", TrainingCommands.Groups, Positions.Sleeping, 0, 1, LogNormal, true),
        new("motd", InformationCommands.Motd, Positions.Dead, 0, 1, LogNormal, true),
        new("news", NoteCommands.News, Positions.Dead, 0, 1, LogNormal, true),
        new("peek", AwarenessCommands.Peek, Positions.Standing, 0, 1, LogNormal, true),
        new("read", InspectCommands.Read, Positions.Resting, 0, 1, LogNormal, true),
        new("report", GroupCommands.Report, Positions.Resting, 0, 1, LogNormal, true),
        new("rules", InformationCommands.Rules, Positions.Dead, 0, 1, LogNormal, true),
        new("score", ScoreCommand.Execute, Positions.Dead, 0, 1, LogNormal, true),
        new("scan", RoomInfoCommands.Scan, Positions.Resting, 0, 1, LogNormal, true),
        new("skills", SkillsCommand.Execute, Positions.Dead, 0, 1, LogNormal, true),
        new("socials", CharacterInfoCommands.Socials, Positions.Dead, 0, 1, LogNormal, true),
        new("show", ToggleCommands.Show, Positions.Dead, 0, 1, LogNormal, true),
        new("spells", CharacterInfoCommands.Spells, Positions.Dead, 0, 1, LogNormal, true),
        new("story", InformationCommands.Story, Positions.Dead, 0, 1, LogNormal, true),
        new("time", TimeCommand.Execute, Positions.Dead, 0, 1, LogNormal, true),
        new("typo", NoteCommands.Typo, Positions.Dead, 0, 1, LogNormal, true),
        new("weather", WeatherCommand.Execute, Positions.Resting, 0, 1, LogNormal, true),
        new("who", WhoCommand.Execute, Positions.Dead, 0, 1, LogNormal, true),
        new("whois", InformationCommands.WhoIs, Positions.Dead, 0, 1, LogNormal, true),
        new("wizlist", StaffRecordCommands.WizList, Positions.Dead, 0, 1, LogNormal, true),
        new("worth", CharacterInfoCommands.Worth, Positions.Sleeping, 0, 1, LogNormal, true),

        // Configuration commands.
        new("alia", PreferenceCommands.AliasAbbreviated, Positions.Dead, 0, 1, LogNormal, false),
        new("alias", PreferenceCommands.Alias, Positions.Dead, 0, 1, LogNormal, true),
        new("autolist", ToggleCommands.AutoList, Positions.Dead, 0, 1, LogNormal, true),
        new("autoassist", ToggleCommands.AutoAssist, Positions.Dead, 0, 1, LogNormal, true),
        new("autoexit", ToggleCommands.AutoExit, Positions.Dead, 0, 1, LogNormal, true),
        new("autogold", ToggleCommands.AutoGold, Positions.Dead, 0, 1, LogNormal, true),
        new("autoloot", ToggleCommands.AutoLoot, Positions.Dead, 0, 1, LogNormal, true),
        new("autosac", ToggleCommands.AutoSac, Positions.Dead, 0, 1, LogNormal, true),
        new("autosplit", ToggleCommands.AutoSplit, Positions.Dead, 0, 1, LogNormal, true),
        new("autostore", ToggleCommands.AutoStore, Positions.Dead, 0, 1, LogNormal, true),
        new("autopeek", ToggleCommands.AutoPeek, Positions.Dead, 0, 1, LogNormal, true),
        new("brief", ToggleCommands.Brief, Positions.Dead, 0, 1, LogNormal, true),
        new("colour", ColourCommands.Execute, Positions.Dead, 0, 1, LogNormal, true),
        new("color", ColourCommands.Execute, Positions.Dead, 0, 1, LogNormal, true),
        new("combine", ToggleCommands.Combine, Positions.Dead, 0, 1, LogNormal, true),
        new("compact", ToggleCommands.Compact, Positions.Dead, 0, 1, LogNormal, true),
        new("description", PreferenceCommands.Description, Positions.Dead, 0, 1, LogNormal, true),
        new("long", ToggleCommands.Long, Positions.Dead, 0, 1, LogNormal, true),
        new("nofollow", GroupCommands.NoFollow, Positions.Dead, 0, 1, LogNormal, true),
        new("noloot", ToggleCommands.NoLoot, Positions.Dead, 0, 1, LogNormal, true),
        new("nosummon", PreferenceCommands.NoSummon, Positions.Dead, 0, 1, LogNormal, true),
        new("notran", PreferenceCommands.NoTran, Positions.Dead, 0, 1, LogNormal, true),
        new("outfit", OutfitCommand.Execute, Positions.Resting, 0, 1, LogNormal, true),
        new("password", PreferenceCommands.Password, Positions.Dead, 0, 1, LogNever, true),
        new("prompt", ToggleCommands.Prompt, Positions.Dead, 0, 1, LogNormal, true),
        new("scroll", PreferenceCommands.Scroll, Positions.Dead, 0, 1, LogNormal, true),
        new("title", PreferenceCommands.Title, Positions.Dead, 0, 1, LogNormal, true),
        new("unalias", PreferenceCommands.Unalias, Positions.Dead, 0, 1, LogNormal, true),
        new("wimpy", WimpyCommand.Execute, Positions.Dead, 0, 1, LogNormal, true),

        // Communication commands.
        new("afk", CommSettingCommands.Afk, Positions.Sleeping, 0, 1, LogNormal, true),
        new("answer", ChannelCommands.AnswerChannel, Positions.Sleeping, 0, 1, LogNormal, true),
        new("ansi", ColourCommands.Execute, Positions.Sleeping, 0, 1, LogNormal, true),
        new("deaf", CommSettingCommands.Deaf, Positions.Dead, 0, 1, LogNormal, true),
        new("emote", SpeakCommands.Emote, Positions.Resting, 0, 1, LogNormal, true),
        new("pmote", EmoteCommands.Pmote, Positions.Resting, 0, 1, LogNormal, true),
        new(".", ChannelCommands.GossipChannel, Positions.Sleeping, 0, 1, LogNormal, false),
        new("gossip", ChannelCommands.GossipChannel, Positions.Sleeping, 0, 1, LogNormal, true),
        new("=", ClanCommands.ClanGossip, Positions.Sleeping, 0, 1, LogNormal, false),
        new("cgossip", ClanCommands.ClanGossip, Positions.Sleeping, 0, 1, LogNormal, true),
        new("-", ChannelCommands.QuestChannel, Positions.Sleeping, 0, 1, LogNormal, false),
        new("qgossip", ChannelCommands.QuestChannel, Positions.Sleeping, 0, 1, LogNormal, true),
        new(",", SpeakCommands.Emote, Positions.Resting, 0, 1, LogNormal, false),
        new("grats", ChannelCommands.GratsChannel, Positions.Sleeping, 0, 1, LogNormal, true),
        new("gtell", GroupTellCommand.Execute, Positions.Dead, 0, 1, LogNormal, true),
        new(";", GroupTellCommand.Execute, Positions.Dead, 0, 1, LogNormal, false),
        new("note", NoteCommands.Note, Positions.Sleeping, 0, 1, LogNormal, true),
        new("pose", EmoteCommands.Pose, Positions.Resting, 0, 1, LogNormal, true),
        new("quest", UtilityCommands.Quest, Positions.Sleeping, 0, 1, LogNormal, true),
        new("ask", ChannelCommands.AskChannel, Positions.Sleeping, 0, 1, LogNormal, true),
        new("quote", ChannelCommands.QuoteChannel, Positions.Sleeping, 0, 1, LogNormal, true),
        new("quiet", CommSettingCommands.Quiet, Positions.Sleeping, 0, 1, LogNormal, true),
        new("reply", TellCommand.Reply, Positions.Sleeping, 0, 1, LogNormal, true),
        new("replay", CommSettingCommands.Replay, Positions.Sleeping, 0, 1, LogNormal, true),
        new("say", SayCommand.Execute, Positions.Resting, 0, 1, LogNormal, true),
        new("'", SayCommand.Execute, Positions.Resting, 0, 1, LogNormal, false),
        new("shout", SpeakCommands.Shout, Positions.Resting, 3, 1, LogNormal, true),
        new("unread", NoteCommands.Unread, Positions.Sleeping, 0, 1, LogNormal, true),
        new("weddings", NoteCommands.Weddings, Positions.Sleeping, 0, 1, LogNormal, true),
        new("yell", SpeakCommands.Yell, Positions.Resting, 0, 1, LogNormal, true),

        // Object manipulation commands.
        new("brandish", ItemCastCommands.Brandish, Positions.Resting, 0, 1, LogNormal, true),
        new("close", DoorCommands.Close, Positions.Resting, 0, 1, LogNormal, true),
        new("drink", ConsumeCommands.Drink, Positions.Resting, 0, 1, LogNormal, true),
        new("drop", DropCommand.Execute, Positions.Resting, 0, 1, LogNormal, true),
        new("eat", ConsumeCommands.Eat, Positions.Resting, 0, 1, LogNormal, true),
        new("envenom", OffhandCommands.Envenom, Positions.Resting, 0, 1, LogNormal, true),
        new("fill", LiquidCommands.Fill, Positions.Resting, 0, 1, LogNormal, true),
        new("give", GiveCommand.Execute, Positions.Resting, 0, 1, LogNormal, true),
        new("heal", ServiceCommands.Heal, Positions.Resting, 0, 1, LogNormal, true),
        new("repent", ServiceCommands.Repent, Positions.Resting, 0, 1, LogNormal, true),
        new("curse", ServiceCommands.Curse, Positions.Resting, 0, 1, LogNormal, true),
        new("hold", WearCommand.Execute, Positions.Resting, 0, 1, LogNormal, true),
        new("list", ShopCommands.List, Positions.Resting, 0, 1, LogNormal, true),
        new("lock", DoorCommands.Lock, Positions.Resting, 0, 1, LogNormal, true),
        new("open", DoorCommands.Open, Positions.Resting, 0, 1, LogNormal, true),
        new("pick", DoorCommands.Pick, Positions.Resting, 0, 1, LogNormal, true),
        new("pour", LiquidCommands.Pour, Positions.Resting, 0, 1, LogNormal, true),
        new("put", PutCommand.Execute, Positions.Resting, 0, 1, LogNormal, true),
        new("quaff", ConsumeCommands.Quaff, Positions.Resting, 0, 1, LogNormal, true),
        new("recite", ItemCastCommands.Recite, Positions.Resting, 0, 1, LogNormal, true),
        new("remove", RemoveCommand.Execute, Positions.Resting, 0, 1, LogNormal, true),
        new("sell", ShopCommands.Sell, Positions.Resting, 0, 1, LogNormal, true),
        new("second", OffhandCommands.Second, Positions.Resting, 0, 1, LogNormal, true),
        new("take", GetCommand.Execute, Positions.Resting, 0, 1, LogNormal, true),
        new("sacrifice", SacrificeCommand.Execute, Positions.Resting, 0, 1, LogNormal, true),
        new("junk", SacrificeCommand.Execute, Positions.Resting, 0, 1, LogNormal, false),
        new("tap", SacrificeCommand.Execute, Positions.Resting, 0, 1, LogNormal, false),
        new("value", ShopCommands.Value, Positions.Resting, 0, 1, LogNormal, true),
        new("wear", WearCommand.Execute, Positions.Resting, 0, 1, LogNormal, true),
        new("zap", ItemCastCommands.Zap, Positions.Resting, 0, 1, LogNormal, true),

        // Combat commands.
        new("backstab", SkillCommands.Backstab, Positions.Fighting, 0, 1, LogNormal, true),
        new("bash", SkillCommands.Bash, Positions.Fighting, 0, 1, LogNormal, true),
        new("bs", SkillCommands.Backstab, Positions.Fighting, 0, 1, LogNormal, false),
        new("berserk", SkillCommands.Berserk, Positions.Fighting, 0, 1, LogNormal, true),
        new("circle", SkillCommands.Circle, Positions.Fighting, 0, 1, LogNormal, true),
        new("feed", SkillCommands.Feed, Positions.Fighting, 0, 1, LogNormal, true),
        new("dirt", SkillCommands.Dirt, Positions.Fighting, 0, 1, LogNormal, true),
        new("disarm", SkillCommands.Disarm, Positions.Fighting, 0, 1, LogNormal, true),
        new("flee", FleeCommand.Execute, Positions.Fighting, 0, 1, LogNormal, true),
        new("gouge", SkillCommands.Gouge, Positions.Fighting, 0, 1, LogNormal, true),
        new("kick", SkillCommands.Kick, Positions.Fighting, 0, 1, LogNormal, true),
        new("murde", MurderCommand.Refuse, Positions.Fighting, 0, 1, LogNormal, false),
        new("murder", MurderCommand.Execute, Positions.Fighting, 0, 1, LogNormal, true),
        new("rescue", SkillCommands.Rescue, Positions.Fighting, 0, 1, LogNormal, false),
        new("surrender", UtilityCommands.Surrender, Positions.Fighting, 0, 1, LogNormal, true),
        new("trip", SkillCommands.Trip, Positions.Fighting, 0, 1, LogNormal, true),

        // Mob command interpreter, placed here for a faster scan.
        new("mob", MobInterpreter.Execute, Positions.Dead, 0, 2, LogNormal, false),

        // Miscellaneous commands.
        new("enter", EnterCommand.Execute, Positions.Standing, 0, 1, LogNormal, true),
        new("follow", GroupCommands.Follow, Positions.Resting, 0, 1, LogNormal, true),
        new("gain", TrainingCommands.Gain, Positions.Standing, 0, 1, LogNormal, true),
        new("go", EnterCommand.Execute, Positions.Standing, 0, 1, LogNormal, false),
        new("groups", TrainingCommands.Groups, Positions.Sleeping, 0, 1, LogNormal, true),
        new("hide", StealthCommands.Hide, Positions.Resting, 0, 1, LogNormal, true),
        new("member", ClanCommands.Member, Positions.Resting, 0, 1, LogNormal, true),
        new("play", PlayCommand.Execute, Positions.Resting, 0, 1, LogNormal, true),
        new("qui", UtilityCommands.QuitAbbreviated, Positions.Dead, 0, 1, LogNormal, false),
        new("quit", QuitCommand.Execute, Positions.Dead, 0, 1, LogNormal, true),
        new("recall", RecallCommand.Execute, Positions.Fighting, 0, 1, LogNormal, true),
        new("/", RecallCommand.Execute, Positions.Fighting, 0, 1, LogNormal, false),
        new("rent", UtilityCommands.Rent, Positions.Dead, 0, 1, LogNormal, false),
        new("save", SaveCommand.Execute, Positions.Dead, 0, 1, LogNormal, true),
        new("sleep", PositionCommands.Sleep, Positions.Sleeping, 0, 1, LogNormal, true),
        new("sneak", StealthCommands.Sneak, Positions.Standing, 0, 1, LogNormal, true),
        new("split", SplitCommand.Execute, Positions.Resting, 0, 1, LogNormal, true),
        new("steal", StealthCommands.Steal, Positions.Standing, 0, 1, LogNormal, true),
        new("train", TrainCommand.Execute, Positions.Resting, 0, 1, LogNormal, true),
        new("track", AwarenessCommands.Track, Positions.Standing, 0, 1, LogNormal, true),
        new("visible", StealthCommands.Visible, Positions.Sleeping, 0, 1, LogNormal, true),
        new("wake", PositionCommands.Wake, Positions.Sleeping, 0, 1, LogNormal, true),
        new("where", CharacterInfoCommands.Where, Positions.Resting, 0, 1, LogNormal, true),
        new("donate", DonationCommands.Donate, Positions.Standing, 5, 1, LogNormal, true),
        new("cdonate", DonationCommands.ClanDonate, Positions.Standing, 5, 1, LogNormal, true),
        new("class", TrainingCommands.Class, Positions.Sleeping, 0, 1, LogNormal, true),
        new("forge", PreferenceCommands.ForgetAbbreviated, Positions.Sleeping, 0, 1, LogNormal, false),
        new("forget", PreferenceCommands.Forget, Positions.Sleeping, 0, 1, LogNormal, true),
        new("remembe", PreferenceCommands.RememberAbbreviated, Positions.Sleeping, 0, 1, LogNormal, false),
        new("remember", PreferenceCommands.Remember, Positions.Sleeping, 0, 1, LogNormal, true),
        new("voodoo", VoodooCommands.Execute, Positions.Standing, 20, 1, LogNormal, true),

        // Immortal commands.
        new("advance", AdvanceCommand.Execute, Positions.Dead, 110, 1, LogAlways, true),
        new("dump", StaffInspectionCommands.Dump, Positions.Dead, 110, 1, LogAlways, false),
        new("trust", StaffRecordCommands.Trust, Positions.Dead, 110, 1, LogAlways, true),
        new("violate", StaffPunishmentCommands.Violate, Positions.Dead, 110, 1, LogAlways, true),
        new("allow", BanCommands.Allow, Positions.Dead, 108, 1, LogAlways, true),
        new("ban", BanCommands.Ban, Positions.Dead, 108, 1, LogAlways, true),
        new("deny", BanCommands.Deny, Positions.Dead, 109, 1, LogAlways, true),
        new("disconnect", StaffControlCommands.Disconnect, Positions.Dead, 107, 1, LogAlways, true),
        new("dupe", StaffRecordCommands.Dupe, Positions.Dead, 109, 1, LogNormal, true),
        new("finger", StaffRecordCommands.Finger, Positions.Dead, 0, 1, LogNormal, true),
        new("flag", StaffFlagCommands.Flag, Positions.Dead, 108, 1, LogAlways, true),
        new("freeze", StaffPunishmentCommands.Freeze, Positions.Dead, 106, 1, LogAlways, true),
        new("permban", BanCommands.PermBan, Positions.Dead, 109, 1, LogAlways, true),
        new("protect", StaffToggleCommands.Protect, Positions.Dead, 109, 1, LogAlways, true),
        new("reboo", ServerControlCommands.RebootSpelled, Positions.Dead, 109, 1, LogNormal, false),
        new("reboot", ServerControlCommands.Reboot, Positions.Dead, 109, 1, LogAlways, true),
        new("set", StaffSetCommands.Set, Positions.Dead, 108, 1, LogNormal, true),
        new("shutdow", ServerControlCommands.ShutdownSpelled, Positions.Dead, 110, 1, LogNormal, false),
        new("shutdown", ServerControlCommands.Shutdown, Positions.Dead, 110, 1, LogAlways, true),
        new("wedpost", StaffRecordCommands.Wedpost, Positions.Dead, 110, 1, LogNormal, true),
        new("wizlock", ServerControlCommands.WizLock, Positions.Dead, 108, 1, LogAlways, true),
        new("force", StaffControlCommands.Force, Positions.Dead, 103, 1, LogNormal, true),
        new("load", StaffWorldCommands.Load, Positions.Dead, 104, 1, LogNormal, true),
        new("newlock", ServerControlCommands.NewLock, Positions.Dead, 109, 1, LogAlways, true),
        new("nochannels", StaffToggleCommands.NoChannels, Positions.Dead, 104, 1, LogAlways, true),
        new("noemote", StaffToggleCommands.NoEmote, Positions.Dead, 105, 1, LogAlways, true),
        new("noclan", ClanCommands.NoClan, Positions.Dead, 107, 1, LogAlways, true),
        new("norestore", StaffToggleCommands.NoRestore, Positions.Dead, 107, 1, LogAlways, true),
        new("noshout", StaffToggleCommands.NoShout, Positions.Dead, 104, 1, LogAlways, true),
        new("notell", StaffToggleCommands.NoTell, Positions.Dead, 105, 1, LogAlways, true),
        new("notitle", StaffToggleCommands.NoTitle, Positions.Dead, 107, 1, LogAlways, true),
        new("pack", StaffWorldCommands.Pack, Positions.Dead, 0, 2, LogNormal, true),
        new("pecho", StaffChannelCommands.PersonalEcho, Positions.Dead, 105, 1, LogNormal, true),
        new("purge", StaffWorldCommands.Purge, Positions.Dead, 102, 1, LogNormal, true),
        new("restore", StaffWorldCommands.Restore, Positions.Dead, 106, 1, LogNormal, true),
        new("sla", StaffPunishmentCommands.SlayShort, Positions.Dead, 107, 1, LogNormal, false),
        new("slay", StaffPunishmentCommands.Slay, Positions.Dead, 107, 1, LogNormal, true),
        new("teleport", ImmortalTravelCommands.Transfer, Positions.Dead, 104, 1, LogNormal, true),
        new("transfer", ImmortalTravelCommands.Transfer, Positions.Dead, 104, 1, LogNormal, true),
        new("corner", StaffPunishmentCommands.Corner, Positions.Dead, 102, 1, LogAlways, true),
        new("twit", StaffPunishmentCommands.Twit, Positions.Dead, 103, 1, LogNormal, true),
        new("pardon", StaffPunishmentCommands.Pardon, Positions.Dead, 103, 1, LogNormal, true),
        new("poofin", ImmortalTravelCommands.PoofIn, Positions.Dead, 102, 1, LogNormal, true),
        new("poofout", ImmortalTravelCommands.PoofOut, Positions.Dead, 102, 1, LogNormal, true),
        new("gecho", StaffChannelCommands.GlobalEcho, Positions.Dead, 106, 1, LogNormal, true),
        new("ghost", StaffToggleCommands.Ghost, Positions.Dead, 102, 1, LogNormal, true),
        new("holylight", StaffToggleCommands.Holylight, Positions.Dead, 102, 1, LogNormal, true),
        new("incognito", StaffToggleCommands.Incognito, Positions.Dead, 102, 1, LogNormal, true),
        new("invis", StaffToggleCommands.Invis, Positions.Dead, 102, 1, LogNormal, false),
        new("log", StaffControlCommands.Log, Positions.Dead, 109, 1, LogAlways, true),
        new("memory", StaffInspectionCommands.Memory, Positions.Dead, 102, 1, LogNormal, true),
        new("mwhere", StaffInspectionCommands.MWhere, Positions.Dead, 102, 1, LogNormal, true),
        new("owhere", StaffInspectionCommands.OWhere, Positions.Dead, 102, 1, LogNormal, true),
        new("peace", StaffPunishmentCommands.Peace, Positions.Dead, 104, 1, LogNormal, true),
        new("allpeace", StaffPunishmentCommands.AllPeace, Positions.Dead, 109, 1, LogNormal, true),
        new("penalty", NoteCommands.Penalty, Positions.Dead, 102, 1, LogNormal, true),
        new("echo", StaffChannelCommands.LocalEcho, Positions.Dead, 102, 1, LogNormal, true),
        new("return", StaffControlCommands.Return, Positions.Dead, 103, 1, LogNormal, true),
        new("snoop", StaffControlCommands.Snoop, Positions.Dead, 106, 1, LogAlways, true),
        new("stat", StaffInspectionCommands.Stat, Positions.Dead, 102, 1, LogNormal, true),
        new("string", StaffInspectionCommands.String, Positions.Dead, 104, 1, LogNormal, true),
        new("switch", StaffControlCommands.Switch, Positions.Dead, 103, 1, LogNormal, true),
        new("wizinvis", StaffToggleCommands.Invis, Positions.Dead, 102, 1, LogNormal, true),
        new("wecho", StaffChannelCommands.WarnEcho, Positions.Dead, 110, 1, LogNormal, true),
        new("vnum", StaffWorldCommands.Vnum, Positions.Dead, 102, 1, LogNormal, true),
        new("zecho", StaffChannelCommands.ZoneEcho, Positions.Dead, 106, 1, LogNormal, true),
        new("clead", ClanCommands.ClanLead, Positions.Dead, 109, 1, LogNormal, true),
        new("clone", StaffWorldCommands.Clone, Positions.Dead, 104, 1, LogNormal, true),
        new("wiznet", StaffChannelCommands.Wiznet, Positions.Dead, 0, 2, LogNormal, true),
        new("immtalk", ImmTalkCommand.Execute, Positions.Dead, 102, 1, LogNormal, true),
        new("imotd", InformationCommands.ImmortalMotd, Positions.Dead, 102, 1, LogNormal, true),
        new(":", ImmTalkCommand.Execute, Positions.Dead, 102, 1, LogNormal, false),
        new("smote", EmoteCommands.Smote, Positions.Dead, 102, 1, LogNormal, true),
        new("prefi", PreferenceCommands.PrefixAbbreviated, Positions.Dead, 102, 1, LogNormal, false),
        new("prefix", PreferenceCommands.Prefix, Positions.Dead, 102, 1, LogNormal, true),
        new("mpoint", QuestItemCommands.QuestPoint, Positions.Dead, 102, 1, LogNormal, true),
        new("mquest", QuestItemCommands.QuestItem, Positions.Dead, 102, 1, LogNormal, true),
        new("randclan", StaffRecordCommands.RandClan, Positions.Dead, 110, 1, LogNormal, true),
        new("sign", NoteCommands.Sign, Positions.Dead, 102, 1, LogNormal, true),
        new("immkiss", StaffPunishmentCommands.ImmKiss, Positions.Dead, 106, 1, LogNormal, true),
        new("squire", StaffRecordCommands.Squire, Positions.Dead, 110, 1, LogAlways, true),
        new("knight", StaffRecordCommands.Knight, Positions.Dead, 110, 1, LogAlways, true),
        new("recover", StaffPunishmentCommands.Recover, Positions.Dead, 102, 1, LogNormal, true),
        new("gset", ImmortalTravelCommands.GSet, Positions.Dead, 102, 1, LogNormal, true),
        new("wizslap", StaffPunishmentCommands.WizSlap, Positions.Dead, 105, 1, LogNormal, true),
        new("wipe", StaffWorldCommands.Wipe, Positions.Dead, 109, 1, LogAlways, true),
        new("mpdump", MobStatements.Dump, Positions.Dead, 102, 1, LogNever, true),
        new("mpstat", MobStatements.Stat, Positions.Dead, 102, 1, LogNever, true),

        // OLC. The C rows supply six initializers, so tier, log, and show come
        // from zero fill except for the explicit LOG_NORMAL log column.
        new("edit", OlcCommand.Edit, Positions.Dead, 0, 0, LogAlways, false),
        new("asave", SaveCommands.Save, Positions.Dead, 0, 0, LogAlways, false),
        new("alist", SaveCommands.ListAreas, Positions.Dead, 0, 0, LogAlways, false),
        new("resets", SaveCommands.Resets, Positions.Dead, 0, 0, LogAlways, false),
        new("redit", OlcCommand.Room, Positions.Dead, 0, 0, LogAlways, false),
        new("medit", OlcCommand.Mobile, Positions.Dead, 0, 0, LogAlways, false),
        new("aedit", OlcCommand.Area, Positions.Dead, 0, 0, LogAlways, false),
        new("oedit", OlcCommand.Object, Positions.Dead, 0, 0, LogAlways, false),
        new("mpedit", MpEditor.Execute, Positions.Dead, 0, 0, LogAlways, false),

        // Commands needed last on the list.
        new("restring", RecordCommands.Restring, Positions.Standing, 0, 1, LogNormal, true),
        new("delet", RecordCommands.DeleteShort, Positions.Dead, 0, 1, LogNormal, false),
        new("delete", RecordCommands.Delete, Positions.Standing, 0, 1, LogNormal, true),
        new("rerol", RecordCommands.RerollShort, Positions.Dead, 0, 2, LogNormal, false),
        new("reroll", RecordCommands.Reroll, Positions.Standing, 0, 2, LogNormal, true),

        // Port additions, after every source row so no abbreviation above moves: nothing in
        // cmd_table starts with `ev`, so `ev` reaches this and `e`, `ex`, and `exa` still reach
        // east, exits, and examine. Nothing starts with `remor`, so `rem` and `remo` still reach
        // remove while the full remort word reaches the new row.
        new("eval", EvalCommand.Eval, Positions.Dead, Levels.HighImmortal, 1, LogAlways, true),
        new("remort", RemortCommand.Execute, Positions.Dead, Levels.Immortal, 1, LogAlways, true),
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
