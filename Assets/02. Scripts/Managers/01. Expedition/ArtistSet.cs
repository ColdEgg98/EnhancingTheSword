using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace Expedition
{
    public sealed class ArtistSet
    {
        public struct Bomb { public int target; public long due; }
        public int two, four, charges;
        public long explosions, corpses, masterpieces;
        public double damage;
        public List<Bomb> bombs = new();
        public List<long> missiles = new();

        internal bool Valid(long now, int size)
        {
            return charges>=0 && charges<EquipmentBalance.Current.artThreshold &&
                bombs!=null && missiles!=null &&
                bombs.TrueForAll(b=>two!=0 && b.target>=0 && b.target<size && b.due>now && b.due-now<=EquipmentBalance.Current.fuseTicks) &&
                missiles.TrueForAll(t=>four==7 && t>now && t-now<=ExpeditionRun.Hz);
        }
    }

    public sealed partial class ExpeditionRun
    {
        public ArtistSet artist = new();
        [JsonIgnore] internal Action<int,bool> ArtistBlast;
        [JsonIgnore] internal Action<int> Ignite;
        // Deaths queue secondary blasts until all victims of the current hit have been resolved.
        readonly Queue<int> fallen = new();

        void EquipArtist(GuildState guild)
        {
            int two=guild.SetRank(2,2), four=guild.SetRank(2,4);
            if(artist==null || artist.two!=two || artist.four!=four)
                artist=new ArtistSet {two=two,four=four};
        }

        void Plant(int target)
        {
            if(artist.two==0)return;
            artist.bombs.Add(new ArtistSet.Bomb {target=target,due=fightingTicks+EquipmentBalance.Current.fuseTicks});
            Ignite?.Invoke(target);
        }

        int ArtistStep(int step)
        {
            foreach(var b in artist.bombs) step=Math.Min(step,(int)(b.due-fightingTicks));
            foreach(long t in artist.missiles) step=Math.Min(step,(int)(t-fightingTicks));
            return step;
        }

        void Blast(int origin,AttackKind kind,double power)
        {
            if(kind!=AttackKind.Masterpiece)
            {
                bool corpse=kind==AttackKind.Corpse;
                ArtistBlast?.Invoke(origin,corpse);
                if(corpse) artist.corpses++;
                else artist.explosions++;
                if(artist.four==7 && ++artist.charges==EquipmentBalance.Current.artThreshold)
                {
                    artist.charges=0;
                    artist.missiles.Add(fightingTicks+Hz);
                }
            }
            else { artist.masterpieces++; ArtistBlast?.Invoke(-1,false); }
            for(int i=front;i<Members.Length;i++)
                if(Members[i].stats.CurrentHP>0)
                    artist.damage+=Resolve(-1,i,kind,power,CriticalRule.Never,false).damage;
        }

        void TickArtist()
        {
            if(artist.two==0)return;
            var rules=EquipmentBalance.Current;
            for(int i=artist.missiles.Count-1;i>=0;i--)
                if(artist.missiles[i]<=fightingTicks)
                {
                    artist.missiles.RemoveAt(i);
                    Blast(-1,AttackKind.Masterpiece,rules.Damage.Masterpiece);
                }
            for(int i=artist.bombs.Count-1;i>=0;i--)
            {
                var b=artist.bombs[i];
                if(b.due>fightingTicks && Status(b.target).CurrentHP>0)continue;
                artist.bombs.RemoveAt(i);
                Blast(b.target,AttackKind.Explosion,rules.Damage.explosion.ForRank(artist.two));
            }
            while(fallen.Count>0)
            {
                int target=fallen.Dequeue();
                for(int i=artist.bombs.Count-1;i>=0;i--)
                    if(artist.bombs[i].target==target)
                    {
                        artist.bombs.RemoveAt(i);
                        Blast(target,AttackKind.Explosion,rules.Damage.explosion.ForRank(artist.two));
                    }
                if(artist.four!=0) Blast(target,AttackKind.Corpse,rules.Damage.corpse.ForRank(artist.four));
            }
        }
    }
}
