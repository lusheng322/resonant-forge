using System;
using System.Collections.Generic;

public enum Mod
{
    LeapArea, LeapStun, ShockLaunch, Pierce, Seek, Relay, Split, Blast, Orbit, Return,
    WideOrbit, SpinLaunch, Pull, Swift, Counter, WideCounter, LongStun, Fusion, Armor, Invincible
}

public enum Form { Base, Spike, Execute, Channel, Pommel, Guard, Echo }

public sealed class SkillBuild
{
    readonly HashSet<Mod> owned = new HashSet<Mod>();
    readonly Form[] forms = new Form[4];

    public bool Add(Mod mod) { return owned.Add(mod); }
    public bool Remove(Mod mod) { return owned.Remove(mod); }
    public bool Owns(Mod mod) { return owned.Contains(mod); }

    public bool Has(Mod mod)
    {
        if (!Owns(mod)) return false;
        switch (mod)
        {
            case Mod.ShockLaunch: return forms[0] == Form.Spike || forms[0] == Form.Execute;
            case Mod.Relay: return Owns(Mod.Seek) && Owns(Mod.Pierce);
            case Mod.Return: return !Owns(Mod.Orbit) || Owns(Mod.Seek);
            case Mod.WideOrbit: return Owns(Mod.Orbit);
            case Mod.WideCounter: return Owns(Mod.Counter);
            case Mod.LongStun: return forms[3] == Form.Pommel;
            case Mod.Swift:
            case Mod.Fusion: return forms[2] == Form.Channel;
            default: return true;
        }
    }

    public Form GetForm(int skill) { return forms[skill]; }

    public bool SetForm(int skill, Form form)
    {
        if (skill < 0 || skill >= forms.Length) return false;
        if (form != Form.Base &&
            !(skill == 0 && (form == Form.Spike || form == Form.Execute)) &&
            !(skill == 2 && form == Form.Channel) &&
            !(skill == 3 && (form == Form.Pommel || form == Form.Guard || form == Form.Echo)))
            return false;
        forms[skill] = form;
        return true;
    }

    public void Clear()
    {
        owned.Clear();
        Array.Clear(forms, 0, forms.Length);
    }

    public void CopyFrom(SkillBuild source)
    {
        if (source == null) throw new ArgumentNullException("source");
        if (ReferenceEquals(this, source)) return;
        owned.Clear();
        owned.UnionWith(source.owned);
        Array.Copy(source.forms, forms, forms.Length);
    }
}
