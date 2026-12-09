/* ORIGENS — Multi-Species Ecosystem v0.1
 * Shared-resource, deterministic, aggregate ecosystem prototype.
 * Experimental JavaScript module; not the authoritative C# engine.
 */
(function (root, factory) {
  const api = factory(typeof module === 'object' && module.exports ? require('./genetic-dynamics.js') : root.ORIGENSGeneticDynamics, typeof module === 'object' && module.exports ? require('./lineage-dynamics.js') : root.ORIGENSLineageDynamics);
  if (typeof module === 'object' && module.exports) module.exports = api;
  if (root) root.ORIGENSMultiSpeciesEcosystem = api;
})(typeof globalThis !== 'undefined' ? globalThis : this, function (Genetics, Lineages) {
  'use strict';
  const VERSION = 1;
  const clone = value => structuredClone(value);
  const finite = (v, name, min = 0, max = Number.MAX_SAFE_INTEGER) => {
    const n = Number(v);
    if (!Number.isFinite(n) || n < min || n > max) throw new RangeError(`${name} fora do intervalo permitido.`);
    return n;
  };
  const integer = (v, name, min = 0) => {
    const n = finite(v, name, min);
    if (!Number.isSafeInteger(n)) throw new RangeError(`${name} deve ser inteiro.`);
    return n;
  };
  class Random {
    constructor(seed) { this.state = (Number(seed) >>> 0) || 1; }
    next() {
      let x = this.state >>> 0;
      x ^= x << 13; x ^= x >>> 17; x ^= x << 5;
      this.state = x >>> 0;
      return this.state / 4294967296;
    }
    round(value) { const n = Math.floor(value); return n + (this.next() < value - n ? 1 : 0); }
  }
  function createEcosystem(config = {}) {
    if (!Genetics || !Lineages) throw new Error('Genetic Dynamics e Lineage Dynamics devem estar carregados.');
    if (!Array.isArray(config.habitats) || !config.habitats.length) throw new TypeError('Informe ao menos um habitat.');
    if (!Array.isArray(config.species) || !config.species.length) throw new TypeError('Informe ao menos uma espécie.');
    if (!config.lineages) throw new TypeError('Informe o registro inicial de linhagens.');
    const lineages = clone(config.lineages);
    Lineages.validateState(lineages);
    const habitats = config.habitats.map(h => {
      if (!h || typeof h.id !== 'string' || !h.id.trim()) throw new TypeError('Habitat exige id textual.');
      const source = h.resourceStocks || (h.resources && typeof h.resources === 'object' ? h.resources : null);
      const stocks = source ? Object.fromEntries(Object.entries(source).sort(([a],[b])=>a.localeCompare(b)).map(([id,v])=>{
        if(!id.trim() || !v || typeof v!=='object') throw new TypeError(`Estoque ambiental inválido em ${h.id}/${id}.`);
        return [id,{stock:finite(v.stock??v.amount??0,`${h.id}.${id}.stock`),maxStock:finite(v.maxStock??v.capacity??Number.MAX_SAFE_INTEGER,`${h.id}.${id}.maxStock`,0.000001),regeneration:finite(v.regeneration??0,`${h.id}.${id}.regeneration`),unit:String(v.unit||'unit'),scale:1}];
      })) : { biomass:{stock:finite(h.resources??1,`${h.id}.resources`),maxStock:finite(h.maxResources??1,`${h.id}.maxResources`,0.000001),regeneration:finite(h.regeneration??0.05,`${h.id}.regeneration`),unit:'biomass',scale:finite(h.resourceUnit??1,`${h.id}.resourceUnit`,0.000001)} };
      for(const [id,r] of Object.entries(stocks)) if(r.stock>r.maxStock) throw new RangeError(`Estoque excede a capacidade em ${h.id}/${id}.`);
      return { id:h.id, neighbors:[...new Set(h.neighbors||[])].map(String).sort(), resourceStocks:stocks,
        // Scalar aliases preserve the v0.1 API for existing callers.
        resources:stocks.biomass?.stock??0,maxResources:stocks.biomass?.maxStock??0,regeneration:stocks.biomass?.regeneration??0,resourceUnit:1 };
    }).sort((a,b)=>a.id.localeCompare(b.id));
    const habitatIds = new Set(habitats.map(h=>h.id));
    if (habitatIds.size !== habitats.length) throw new Error('IDs de habitat duplicados.');
    for (const h of habitats) {
      if (h.resources > h.maxResources) throw new RangeError(`Recursos excedem o máximo em ${h.id}.`);
      for (const n of h.neighbors) if (!habitatIds.has(n)) throw new Error(`Habitat vizinho inexistente: ${n}`);
    }
    const species = config.species.map(s => {
      if (!s || typeof s.id !== 'string' || !s.id.trim()) throw new TypeError('Espécie exige id textual.');
      if (!s.genetics || String(s.genetics.speciesId) !== s.id) throw new Error(`Pool genético deve pertencer à espécie ${s.id}.`);
      const populations = {};
      for (const id of habitatIds) populations[id] = integer((s.populations || {})[id] ?? 0, `${s.id}.${id}.population`);
      for (const id of Object.keys(s.populations || {})) if (!habitatIds.has(id)) throw new Error(`Espécie ${s.id} referencia habitat inexistente: ${id}`);
      const genetic = clone(s.genetics);
      if (genetic.tick !== (config.tick ?? 0)) throw new RangeError(`Tick genético incompatível para ${s.id}.`);
      const geneticById = new Map(genetic.habitats.map(h=>[h.id,h]));
      if (geneticById.size !== habitats.length) throw new Error(`Habitats genéticos incompatíveis para ${s.id}.`);
      for (const id of habitatIds) if (!geneticById.has(id) || geneticById.get(id).population !== populations[id]) throw new Error(`População genética incompatível em ${s.id}/${id}.`);
      const resourceDemands=normalizeDemands(s.resourceDemands,s.resourceUse,s.id);
      return { id:s.id, name:s.name == null ? null : String(s.name), lineageId:String(s.lineageId || `lineage-${s.id}`), populations,
        resourceDemands,
        resourceUse:finite(s.resourceUse ?? resourceDemands.biomass?.perCapita ?? 0.01, `${s.id}.resourceUse`, 0), reproductionRate:finite(s.reproductionRate ?? 0.2, `${s.id}.reproductionRate`, 0, 1),
        mortalityRate:finite(s.mortalityRate ?? 0.05, `${s.id}.mortalityRate`, 0, 1), shortageMortality:finite(s.shortageMortality ?? 0.5, `${s.id}.shortageMortality`, 0, 1), genetics:genetic };
    }).sort((a,b)=>a.id.localeCompare(b.id));
    if (new Set(species.map(s=>s.id)).size !== species.length) throw new Error('IDs de espécie duplicados.');
    if (new Set(species.map(s=>s.lineageId)).size !== species.length) throw new Error('v0.1 exige uma linhagem exclusiva por espécie.');
    for(const s of species) for(const id of Object.keys(s.resourceDemands)) for(const h of habitats) if(!Object.hasOwn(h.resourceStocks,id)) throw new Error(`Recurso demandado inexistente em ${h.id}: ${id}`);
    const tick=integer(config.tick ?? 0,'tick');
    if(lineages.tick!==tick) throw new RangeError('Ecossistema e linhagens devem iniciar no mesmo tick.');
    if(lineages.species.length!==species.length || lineages.lineages.length!==species.length) throw new Error('O registro deve conter uma espécie e uma linhagem por população ecológica.');
    for(const s of species){
      const lin=lineages.lineages.find(x=>x.id===s.lineageId), sp=lineages.species.find(x=>x.id===s.id), pop=lineages.populations.find(x=>x.lineageId===s.lineageId);
      if(!lin||!sp||lin.speciesId!==s.id||!pop) throw new Error(`Identidade/linhagem ausente para ${s.id}.`);
      for(const h of habitats) if((pop.byHabitat[h.id]||0)!==s.populations[h.id]) throw new Error(`População de linhagem incompatível em ${s.id}/${h.id}.`);
    }
    return { version:VERSION, tick, seed:(Number(config.seed ?? 1)>>>0)||1, rngState:(Number(config.seed ?? 1)>>>0)||1, habitats, species, lineages, events:[] };
  }
  function normalizeDemands(input,legacy,id){
    const source=input||{biomass:legacy??0.01};
    if(!source||typeof source!=='object'||Array.isArray(source)) throw new TypeError(`${id}.resourceDemands deve ser um objeto.`);
    return Object.fromEntries(Object.entries(source).sort(([a],[b])=>a.localeCompare(b)).map(([key,value])=>{
      const spec=typeof value==='number'?{perCapita:value}:value;
      if(!spec||typeof spec!=='object') throw new TypeError(`Demanda inválida: ${id}/${key}.`);
      return [key,{perCapita:finite(spec.perCapita??spec.amount??0,`${id}.${key}.perCapita`),essential:spec.essential!==false}];
    }));
  }
  function validateEcosystem(state) {
    if (!state || state.version!==VERSION || !Array.isArray(state.habitats) || !Array.isArray(state.species) || !state.lineages) throw new TypeError('Estado multiespécie incompatível.');
    const ids = new Set(state.habitats.map(h=>h.id));
    if (ids.size!==state.habitats.length) throw new Error('Habitats duplicados.');
    for(const h of state.habitats){
      if(!h.resourceStocks||typeof h.resourceStocks!=='object'||Array.isArray(h.resourceStocks)) throw new TypeError(`Estoques ambientais ausentes em ${h.id}.`);
      for(const [id,r] of Object.entries(h.resourceStocks)){
        finite(r.stock,`${h.id}.${id}.stock`);finite(r.maxStock,`${h.id}.${id}.maxStock`,0.000001);finite(r.regeneration,`${h.id}.${id}.regeneration`);
        if(r.stock>r.maxStock) throw new RangeError(`Estoque excede a capacidade em ${h.id}/${id}.`);
      }
    }
    Lineages.validateState(state.lineages);
    if(state.lineages.tick!==state.tick) throw new Error('Tick do registro de linhagens dessincronizado.');
    const speciesIds = new Set(), lineageIds = new Set();
    for (const s of state.species) {
      if (speciesIds.has(s.id) || lineageIds.has(s.lineageId)) throw new Error('Identidade de espécie/linhagem duplicada.');
      speciesIds.add(s.id); lineageIds.add(s.lineageId);
      for(const id of Object.keys(s.resourceDemands||{})) if(state.habitats.some(h=>!Object.hasOwn(h.resourceStocks,id))) throw new Error(`Recurso demandado inexistente: ${id}`);
      if (s.genetics.tick!==state.tick || s.genetics.speciesId!==s.id) throw new Error(`Genética dessincronizada para ${s.id}.`);
      const genes = new Map(s.genetics.habitats.map(h=>[h.id,h]));
      for (const h of state.habitats) if (!genes.has(h.id) || genes.get(h.id).population!==s.populations[h.id]) throw new Error(`População genética dessincronizada em ${s.id}/${h.id}.`);
      for (const id of Object.keys(s.populations)) if (!ids.has(id)) throw new Error(`Habitat inexistente em ${s.id}: ${id}`);
      const lp=state.lineages.populations.find(p=>p.lineageId===s.lineageId);
      if(!lp) throw new Error(`População de linhagem ausente: ${s.lineageId}`);
      for(const id of ids) if((lp.byHabitat[id]||0)!==(s.populations[id]||0)) throw new Error(`População de linhagem dessincronizada em ${s.id}/${id}.`);
    }
    return true;
  }
  function step(state, options = {}) {
    validateEcosystem(state);
    const rng = new Random(state.rngState);
    const habitats = state.habitats.map(h=>{
      const stocks={};
      for(const [id,r] of Object.entries(h.resourceStocks||{})){
        const regenerated=Math.min(r.regeneration,r.maxStock-r.stock);
        stocks[id]={...r,initialStock:r.stock,regenerated,discardedRegeneration:r.regeneration-regenerated,stock:r.stock+regenerated};
      }
      const biomass=stocks.biomass;
      return {...h,neighbors:[...h.neighbors],resourceStocks:stocks,resources:biomass?.stock??0};
    });
    const species = clone(state.species), events=[], diagnostics=[];
    for (const habitat of habitats) {
      const members=species.map(s=>({species:s,population:s.populations[habitat.id]||0})).filter(x=>x.population>0);
      const resourceResults={};
      for(const [id,stock] of Object.entries(habitat.resourceStocks)){
        const requested=members.map(m=>({member:m,demand:m.population*(m.species.resourceDemands[id]?.perCapita||0)}));
        const demand=requested.reduce((sum,x)=>sum+x.demand,0), available=stock.stock*stock.scale, fulfillment=demand>0?Math.min(1,available/demand):1, consumed=Math.min(available,demand);
        stock.stock=Math.max(0,stock.stock-consumed/stock.scale);
        resourceResults[id]={initialStock:stock.initialStock,regeneration:stock.regeneration,regenerated:stock.regenerated,demand,available,consumed,consumedStock:consumed/stock.scale,finalStock:stock.stock,discarded:stock.discardedRegeneration,fulfillment,unit:stock.unit};
      }
      habitat.resources=habitat.resourceStocks.biomass?.stock??0;
      const satisfactionBySpecies={};
      for(const m of members){
        const limiting=Object.entries(m.species.resourceDemands).filter(([id,d])=>d.essential&&d.perCapita>0).map(([id])=>resourceResults[id]?.fulfillment??0);
        satisfactionBySpecies[m.species.id]=limiting.length?Math.min(...limiting):1;
      }
      const biomass=resourceResults.biomass||{demand:0,available:0,consumed:0,fulfillment:1};
      diagnostics.push({habitatId:habitat.id,demand:biomass.demand,available:biomass.available,consumed:biomass.consumed,satisfaction:members.length?Math.min(...Object.values(satisfactionBySpecies)):1,resources:resourceResults,satisfactionBySpecies});
      for (const member of members) {
        const s=member.species, old=member.population, satisfaction=satisfactionBySpecies[s.id];
        const births=rng.round(old*s.reproductionRate*satisfaction);
        const deaths=Math.min(old,rng.round(old*(s.mortalityRate+s.shortageMortality*(1-satisfaction))));
        s.populations[habitat.id]=Math.max(0,old+births-deaths);
        if(births) events.push({type:'ecosystem.births',tick:state.tick,speciesId:s.id,habitatId:habitat.id,count:births});
        if(deaths) events.push({type:'ecosystem.deaths',tick:state.tick,speciesId:s.id,habitatId:habitat.id,count:deaths});
        if(old>0 && s.populations[habitat.id]===0) events.push({type:'ecosystem.local_extinction',tick:state.tick,speciesId:s.id,habitatId:habitat.id});
      }
    }
    for (const s of species) {
      const populations={...s.populations}, previousTotal=Object.values(s.populations).reduce((a,b)=>a+b,0);
      s.genetics=Genetics.step(s.genetics,{populations});
      const total=Object.values(populations).reduce((a,b)=>a+b,0);
      if(total===0 && previousTotal>0) events.push({type:'ecosystem.species_extinct',tick:state.tick,speciesId:s.id,lineageId:s.lineageId});
    }
    const nextTick=state.tick+1;
    const nextLineages=Lineages.step(state.lineages,{
      populationUpdates:species.map(s=>({lineageId:s.lineageId,byHabitat:{...s.populations}})),
      observations: options.observations || []
    });
    const speciationEvents=nextLineages.events.filter(e=>e.type==='speciation'&&e.tick===nextTick);
    for(const event of speciationEvents){
      const parent=species.find(s=>s.id===event.parentSpeciesId);
      if(!parent) throw new Error('Espécie ancestral não encontrada para concluir a especiação.');
      const childLineage=nextLineages.lineages.find(l=>l.id===event.lineageId);
      const childPopulation=nextLineages.populations.find(p=>p.lineageId===event.lineageId);
      if(!childLineage||!childPopulation) throw new Error('Registro descendente incompleto após especiação.');
      const partition=Genetics.partitionState(parent.genetics,{childSpeciesId:event.speciesId,childPopulations:childPopulation.byHabitat});
      parent.genetics=partition.parentState;
      parent.populations=Object.fromEntries(partition.parentState.habitats.map(h=>[h.id,h.population]));
      const childSpeciesRecord=nextLineages.species.find(s=>s.id===event.speciesId);
      const child={
        id:event.speciesId,name:childSpeciesRecord?.name??null,parentSpeciesId:event.parentSpeciesId,
        lineageId:event.lineageId,populations:Object.fromEntries(partition.childState.habitats.map(h=>[h.id,h.population])),
        resourceUse:parent.resourceUse,reproductionRate:parent.reproductionRate,mortalityRate:parent.mortalityRate,
        shortageMortality:parent.shortageMortality,resourceDemands:clone(parent.resourceDemands),genetics:partition.childState
      };
      species.push(child);
      events.push({...event,type:'ecosystem.speciation'});
    }
    const next={...state,tick:nextTick,rngState:rng.state,habitats,species:species.sort((a,b)=>a.id.localeCompare(b.id)),lineages:nextLineages,events:[...state.events,...events],lastDiagnostics:diagnostics};
    validateEcosystem(next);
    return next;
  }
  function summary(state) {
    validateEcosystem(state);
    return {tick:state.tick,totalPopulation:state.species.reduce((sum,s)=>sum+Object.values(s.populations).reduce((a,b)=>a+b,0),0),
      habitats:state.habitats.map(h=>({id:h.id,resources:h.resources,maxResources:h.maxResources,resourceStocks:clone(h.resourceStocks)})),
      species:state.species.map(s=>({id:s.id,name:s.name,lineageId:s.lineageId,totalPopulation:Object.values(s.populations).reduce((a,b)=>a+b,0),populations:{...s.populations},geneticFrequencies:Genetics.frequencies(s.genetics)})),
      events:state.events.filter(e=>e.tick===state.tick-1), lineageEvents:state.lineages.events.filter(e=>e.tick===state.tick), diagnostics:clone(state.lastDiagnostics||[])};
  }
  return {VERSION,createEcosystem,step,summary,validateEcosystem};
});
