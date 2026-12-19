using UnityEngine;

namespace Breakwater
{
    internal sealed class Syndicate
    {
        public int Turf { get; private set; }
        public int Cash { get; private set; }=125;
        public float Health { get; private set; }=100;
        public float Heat { get; private set; }
        public float Elapsed { get; private set; }
        public float Payday { get; private set; }=20;
        public int Crew { get; private set; }
        public int Investments { get; private set; }
        public int Income => Turf*65+Investments*55-Crew*20;
        public bool Won => Turf==3;
        public bool Busted => Heat>=100;
        public bool Lost => Health<=0||Busted;
        float danger;
        public void Tick(float dt)
        {
            Elapsed+=dt;
            danger-=dt;
            if(danger<=0)
            {
                Heat=Mathf.Max(0,Heat-dt*1.35f);
                Health=Mathf.Min(100,Health+dt*2.7f);
            }
            if(Turf==0)return;
            Payday-=dt;
            if(Payday<=0){ Cash+=Income; Payday+=20; }
        }
        public void Damage(float amount)
        {
            danger=5;
            Health=Mathf.Max(0,Health-amount*(1-.18f*Crew));
        }
        public void Noise(float amount)
        {
            Heat=Mathf.Min(100,Heat+amount);
            danger=5;
        }
        public void Defeat() => Cash+=65;
        public string Claim(int site)
        {
            if(site!=Turf)return "Already under your flag";
            if(site==1&&Cash<275)return "Need $275 for the deed";
            Cash+=site==0?325:site==1?-275:900;
            Turf++;
            Health=100;
            return site==0?"Ledger taken   /   Marlin income unlocked":site==1?"Garage secured   /   Pier Nine is open":"The quay is yours";
        }
        public string Buy(int option)
        {
            if(Turf==0)return "Take the Marlin ledger first";
            switch(option)
            {
                case 1:
                    if(Crew>=2)return "All positions filled";
                    if(Cash<180)break;
                    Cash-=180;Crew++;
                    return "Protection hired";
                case 2:
                    if(Heat<1)return "No police attention";
                    if(Cash<100)break;
                    Cash-=100;Heat=Mathf.Max(0,Heat-47);
                    return "The watch looks away";
                case 3:
                    if(Investments>=Turf)return "All holdings improved";
                    if(Cash<150)break;
                    Cash-=150;Investments++;
                    return "Income increased";
            }
            return "Insufficient cash";
        }
    }
}
