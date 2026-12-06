using RotMud.Core.Domain;

namespace RotMud.Server.Scripting;

/// <summary>
/// Live views over the ref-return struct properties the interpreter cannot box.
/// </summary>
/// <remarks>
/// <see cref="Character.Vitals"/> returns a <c>ref Vitals</c>. Reading it as an object would copy
/// the struct and every later assignment would be lost. The view forwards each member to the live
/// character, so <c>Self.Vitals.Hit = 10</c> changes the character the pulse loop is driving.
/// </remarks>
internal static class DomainViews
{
    public static void Register(MemberRegistry registry)
    {
        registry.RegisterType(typeof(VitalsView), "Vitals");
        registry.RegisterProperty(
            typeof(Character),
            "Vitals",
            static target => ScriptValue.FromObject(new VitalsView((Character)target)));

        registry.RegisterProperty(
            typeof(VitalsView),
            "Hit",
            static target => ScriptValue.FromObject(((VitalsView)target).Hit),
            static (target, value) => ((VitalsView)target).Hit = value.To<short>());
        registry.RegisterProperty(
            typeof(VitalsView),
            "MaxHit",
            static target => ScriptValue.FromObject(((VitalsView)target).MaxHit),
            static (target, value) => ((VitalsView)target).MaxHit = value.To<short>());
        registry.RegisterProperty(
            typeof(VitalsView),
            "Mana",
            static target => ScriptValue.FromObject(((VitalsView)target).Mana),
            static (target, value) => ((VitalsView)target).Mana = value.To<short>());
        registry.RegisterProperty(
            typeof(VitalsView),
            "MaxMana",
            static target => ScriptValue.FromObject(((VitalsView)target).MaxMana),
            static (target, value) => ((VitalsView)target).MaxMana = value.To<short>());
        registry.RegisterProperty(
            typeof(VitalsView),
            "Move",
            static target => ScriptValue.FromObject(((VitalsView)target).Move),
            static (target, value) => ((VitalsView)target).Move = value.To<short>());
        registry.RegisterProperty(
            typeof(VitalsView),
            "MaxMove",
            static target => ScriptValue.FromObject(((VitalsView)target).MaxMove),
            static (target, value) => ((VitalsView)target).MaxMove = value.To<short>());
        registry.RegisterProperty(
            typeof(VitalsView),
            "Stun",
            static target => ScriptValue.FromObject(((VitalsView)target).Stun),
            static (target, value) => ((VitalsView)target).Stun = value.To<int>());
    }

    /// <summary>A live view over one character's vitals.</summary>
    internal sealed class VitalsView(Character character)
    {
        public short Hit
        {
            get => character.Vitals.Hit;
            set => character.Vitals.Hit = value;
        }

        public short MaxHit
        {
            get => character.Vitals.MaxHit;
            set => character.Vitals.MaxHit = value;
        }

        public short Mana
        {
            get => character.Vitals.Mana;
            set => character.Vitals.Mana = value;
        }

        public short MaxMana
        {
            get => character.Vitals.MaxMana;
            set => character.Vitals.MaxMana = value;
        }

        public short Move
        {
            get => character.Vitals.Move;
            set => character.Vitals.Move = value;
        }

        public short MaxMove
        {
            get => character.Vitals.MaxMove;
            set => character.Vitals.MaxMove = value;
        }

        public int Stun
        {
            get => character.Vitals.Stun;
            set => character.Vitals.Stun = value;
        }
    }
}
