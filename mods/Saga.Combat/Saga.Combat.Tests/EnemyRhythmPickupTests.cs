using System;
using System.Linq;
using Saga.Combat.Logic;
using Xunit;

namespace Saga.Combat.Tests;

public sealed class EnemyRhythmPickupTests
{
    private static readonly EnemyPattern Wolf =
        EnemyRhythmRules.Patterns.Single(p=>p.Actor=="FaeWolfIce_RtD");
    private const string Frost="Wolf_Attack3frost_RtD";

    [Fact]
    public void OnlyTheEnrolledItemOnThisWolfResolves()
    {
        var first=new EnemyPickupOrigins<string>();
        var second=new EnemyPickupOrigins<string>();
        var actual=new string('x',2);
        var lookalike=new string('x',2);
        first.Remember(Wolf,actual,Frost,"attack3");
        Assert.Equal(Frost,first.Resolve(actual,"attack3"));
        Assert.Null(first.Resolve(lookalike,"attack3"));
        Assert.Null(second.Resolve(actual,"attack3"));
        Assert.Null(first.Resolve(actual,"different"));
    }

    [Theory]
    [InlineData("Wolf_Attack3lightening_RtD","attack3")]
    [InlineData("Wolf_Attack3frost_RtD","attack2")]
    [InlineData(null,"attack3")]
    [InlineData("Wolf_Attack3frost_RtD",null)]
    public void ANewPickupCannotKeepAnObsoleteBinding(string prefab,string clip)
    {
        var known=new EnemyPickupOrigins<object>();
        object item=new();
        known.Remember(Wolf,item,Frost,"attack3");
        known.Remember(Wolf,item,prefab,clip);
        Assert.Null(known.Resolve(item,"attack3"));
        Assert.Null(known.Resolve(null,"attack3"));
    }

    [Fact]
    public void EveryDeclaredMoveKeepsItsOwnIdentity()
    {
        foreach(var pattern in EnemyRhythmRules.Patterns)
        {
            var known=new EnemyPickupOrigins<object>();
            foreach(var move in pattern.Moves)
            {
                var item=new object();
                known.Remember(pattern,item,move.Weapon,move.Animation);
                known.Remember(pattern,item,move.Weapon,move.Animation);
                Assert.Equal(move.Weapon,known.Resolve(item,move.Animation));
            }
        }
    }
}
