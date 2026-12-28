using System;
using System.Collections.Generic;

namespace GeneGearSim.Canonical
{
    public sealed class BlueprintOrder
    {
        public string Product, Reason;
        public CanonicalUnit Shop;
        public readonly List<string> Materials=new List<string>();
        public double Seconds;
        public bool Ready => Shop!=null && string.IsNullOrEmpty(Reason);
        internal string Ticket => Product+"|"+string.Join("|",Materials);
    }

    public sealed partial class CanonicalSimulation
    {
        // The preview never touches live inventory. Reserve one copy of each basic part
        // still needed by this host, then spend the rest on the frame and tags, in order.
        public List<BlueprintOrder> PreviewProduction(Blueprint print,CanonicalUnit host)
        {
            var orders=new List<BlueprintOrder>();
            if (!CurrentField || !Live || !Plan.Has("blueprint") || print==null || !print.Valid() ||
                host==null || !host.Alive || host.Fused || host.DormantUntil>Time ||
                host.CardId!=print.card || !Units.Contains(host)) return orders;

            var stock=new List<string>(Warehouse);
            foreach(string part in print.parts)
                if (Workshop.BasicPart(part) && !host.Parts.Contains(part) && !stock.Remove(part))
                    orders.Add(new BlueprintOrder{Product=part,Reason="基础件缺货，清波或回收后再装配"});
            double energy=Energy;
            if (!string.IsNullOrEmpty(print.structure) && host.Structure!=print.structure)
                Schedule(print.structure);
            foreach(string part in print.parts)
                if (Workshop.IsTag(part) && !host.Parts.Contains(part)) Schedule(part);
            return orders;

            void Schedule(string product)
            {
                if (stock.Contains(product)) return;
                var order=new BlueprintOrder{Product=product};
                orders.Add(order);
                string side=Workshop.Side(product);
                string facility=side=="G" ? Workshop.GeneShop : Workshop.MetalShop;
                int needed=Workshop.Ingredients(product), price=Workshop.Energy(product);
                if (!Plan.Has(product)) { order.Reason="尚未研发"; return; }
                if (Workshop.IsTag(product) && FactionId!="chaos") { order.Reason="混合协议专属"; return; }
                string obstacle="需要"+Workshop.Name(facility);
                int bestQueue=int.MaxValue;
                foreach(var shop in Units)
                {
                    if (!shop.Alive || shop.CardId!=facility) continue;
                    int queued=shop.Jobs.Count;
                    double work=Workshop.Seconds(product);
                    foreach(var job in shop.Jobs)
                    {
                        if (job.Product==product)
                        {
                            order.Shop=null;
                            order.Reason=$"已排入 {shop.Row+1} 行 {shop.Col+1} 列，完成后再套用";
                            return;
                        }
                        work+=job.Remaining;
                    }
                    foreach(var planned in orders) if (planned!=order && planned.Shop==shop)
                    {
                        work+=Workshop.Seconds(planned.Product);
                        queued++;
                    }
                    if (queued>=3) { obstacle="制备队列已满"; continue; }
                    if (shop.DormantUntil>Time) { obstacle="制备建筑已封停"; continue; }
                    double rate=FabricationRate(shop);
                    if (rate<=0) { obstacle="制备建筑断电或受干扰"; continue; }
                    double finish=work/rate;
                    if (order.Shop!=null && (finish>order.Seconds || finish==order.Seconds &&
                        (queued>bestQueue || queued==bestQueue && shop.Id>order.Shop.Id))) continue;
                    order.Shop=shop;
                    order.Seconds=finish;
                    bestQueue=queued;
                }
                if (order.Shop==null) { order.Reason=obstacle; return; }
                if (energy<price) { order.Reason="能量不足，需 "+price; order.Shop=null; return; }
                foreach(string part in stock)
                    if (Workshop.BasicPart(part) && Workshop.Side(part)==side)
                    {
                        order.Materials.Add(part);
                        if (order.Materials.Count==needed) break;
                    }
                if (order.Materials.Count!=needed)
                {
                    order.Reason=$"预留装配件后还缺 {needed-order.Materials.Count} 个 {side} 基础件";
                    order.Shop=null;
                    return;
                }
                energy-=price;
                foreach(string part in order.Materials) stock.Remove(part);
            }
        }

        // A recording must survive changes to the research ledger and the saved blueprint.
        // Validate the whole bill, including duplicate materials, before taking any payment.
        internal bool ProduceFromBlueprint(int shopId,string ticket)
        {
            if (!CurrentField || !Plan.Has("blueprint") || string.IsNullOrEmpty(ticket) || ticket.Length>128)
                return false;
            var fields=ticket.Split('|');
            var shop=UnitById(shopId);
            var product=fields[0];
            string reason=ProductionReason(shop,product);
            if (reason!="") return Reject(reason);
            if (FabricationRate(shop)<=0 || fields.Length!=1+Workshop.Ingredients(product)) return false;
            var available=new List<string>(Warehouse);
            var job=new Fabrication{Product=product,Remaining=Workshop.Seconds(product)};
            for(int i=1;i<fields.Length;i++)
            {
                string item=fields[i];
                if (!Workshop.BasicPart(item) || Workshop.Side(item)!=Workshop.Side(product) ||
                    !available.Remove(item)) return false;
                job.Paid.Add(item);
            }
            return StartJob(shop,job);
        }
    }
}
