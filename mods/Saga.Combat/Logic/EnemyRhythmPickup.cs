using System.Runtime.CompilerServices;

namespace Saga.Combat.Logic;

// ItemDrop.Awake looks up the item in ObjectDB. Some NPC-only attacks
// exist only in ZNetScene. Key by the exact pickup, never by a shared label.
internal sealed class EnemyPickupOrigins<T> where T:class
{
    private sealed class Origin
    {
        internal string Weapon,Clip;
    }

    private readonly ConditionalWeakTable<T,Origin> sources=new();

    internal void Remember(EnemyPattern pattern,T item,string weapon,string clip)
    {
        if(item==null)return;
        sources.Remove(item);
        if(pattern.Matches(weapon,clip))sources.Add(item,new Origin{Weapon=weapon,Clip=clip});
    }

    internal string Resolve(T item,string clip) =>
        item!=null && sources.TryGetValue(item,out var known) && known.Clip==clip?known.Weapon:null;
}
