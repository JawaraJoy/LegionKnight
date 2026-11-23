const { DataApi } = require("@unity-services/cloud-save-1.4");
const { PlayerNamesApi } = require("@unity-services/player-names-1.0");

const canonical = value => value.normalize("NFKC").toLowerCase();
const display = tagged => tagged ? tagged.replace(/#[0-9]+$/, "") : "";
const statusOf = error => error.response && error.response.status;
const leaseMs = 60000; // Longer than the Cloud Code invocation deadline.

function location(name) {
    let encoded = "";
    let hash = 0;
    for (let i = 0; i < name.length; i++) {
        const unit = name.charCodeAt(i);
        encoded += unit.toString(16).padStart(4, "0");
        hash = (Math.imul(hash, 31) + unit) >>> 0;
    }
    return ["aj_names_v1_" + (hash % 65536).toString(16), "n" + encoded,
        "aj_legacy_names_v1_" + (hash % 256).toString(16)];
}

// The rollout snapshot includes accounts that have not logged in with the new client.
async function legacyTaken(api, names, project, name, playerId) {
    const [, encoded, bucket] = location(name);
    const rows = (await api.getPrivateCustomItems(project, bucket, ["names"])).data.results;
    const historical = rows.length ? rows[0].value[encoded] || [] : [];
    for (const id of historical) {
        if (id === playerId) continue;
        try {
            const actual = (await names.getName(id, false)).data.name;
            if (actual && canonical(display(actual)) === name) return true;
        } catch (error) {
            if (statusOf(error) !== 404) throw error;
        }
    }
    return false;
}

// A delayed first writer may initialize the fence twice. It can never overwrite
// the data row. All data writes compare the latest fence in the same atomic batch.
async function change(api, project, id, key, update) {
    for (let attempt = 0; attempt < 10; attempt++) {
        const read = await api.getPrivateCustomItems(project, id, [key, "fence"]);
        const rows = read.data.results;
        const fence = rows.find(item => item.key === "fence");
        if (!fence) {
            await api.setPrivateCustomItem(project, id, { key: "fence", value: 0 });
            continue;
        }
        const row = rows.find(item => item.key === key);
        const before = row ? row.value : null;
        const after = update(before);
        if (after === before) return before;
        try {
            await api.setPrivateCustomItemBatch(project, id, { data: [
                { key: "fence", value: fence.value + 1, writeLock: fence.writeLock },
                { key, value: after }
            ] });
            return after;
        } catch (error) {
            if (statusOf(error) !== 409) throw error;
        }
    }
    throw Error("Name registry busy");
}

const axios = require("axios-0.21");
const price = 800;
const revisionOf = state => state.revision || 0;
const invalidName = value => !value || value.length > 20 || /[\s\x00-\x1f\x7f-\x9f<>]/u.test(value);

// Paid Diamonds share a conflict fence with purchases and rank rewards. A hold can be
// replayed or returned after a rejected name, even when the original reply was lost.
async function walletHold(context, op, refund) {
    const amount = op.cost;
    if (!amount) return true;
    const cloud = axios.create({ baseURL: "https://cloud-save.services.api.unity.com/v1/data/projects/" +
        context.projectId + "/players/" + context.playerId, headers: { Authorization: "Bearer " + context.serviceToken }, timeout: 5000 });
    const balance = "iap_diamonds_v2", fence = "iap_purchase_fence_v1", receipt = "aj_rename_pay_" + op.id;
    for (let i = 0; i < 8; i++) {
        const rows = (await cloud.get("/items?keys=" + [balance, fence, receipt].join("&keys="))).data.results;
        const find = key => rows.find(row => row.key === key);
        const lock = find(fence), cash = find(balance), paid = find(receipt);
        if (!lock) {
            await cloud.post("/item-batch", { data: [{ key: fence, value: op.id }] });
            continue;
        }
        if (paid && Math.abs(paid.value) !== amount) throw Error("Receipt mismatch");
        if (paid && (paid.value < 0 || !refund)) return paid.value > 0;
        if (refund && !paid) return true;
        const old = cash ? cash.value : 0, next = old + (refund ? amount : -amount);
        if (!Number.isSafeInteger(next) || next > 2147483647) throw Error("Invalid wallet balance");
        if (next < 0) return false;
        const write = (key,value,row) => row ? {key,value,writeLock:row.writeLock} : {key,value};
        try {
            await cloud.post("/item-batch", {data:[write(balance,next,cash),write(receipt,refund?-amount:amount,paid),
                write(fence,op.id+(refund?"r":"h"),lock)]});
            return true;
        } catch (error) { if (statusOf(error) !== 409) throw error; }
    }
    throw Error("Wallet busy");
}

const execute = async ({ params, context }) => {
    const { projectId, playerId } = context;
    if (!playerId) throw Error("Sign-in required");
    const action = params.action;
    if (!["sync","rename","quote","confirm"].includes(action)) throw Error("Unknown action");
    const billing = action === "confirm";
    const req = billing ? JSON.parse(params.name) : null;
    if (billing && (!req || !/^[0-9a-f]{32}$/.test(req.id) || !Number.isSafeInteger(req.revision) ||
        req.revision < 0 ||
        typeof req.name !== "string" || invalidName(req.name))) return {status:"invalid",protocol:2};
    const data = new DataApi(context), names = new PlayerNamesApi(context);
    const account = "aj_rename_v1_" + playerId;
    const lease = Date.now().toString(36) + Math.random().toString(36);
    const changeAccount = update => change(data, projectId, account, "state", update);
    let state = await changeAccount(old => old && old.until > Date.now() ? old :
        {...(old || {tracked:[]}), lease, until:Date.now()+leaseMs});
    if (state.lease !== lease) return {status:"retry",protocol:2};
    async function save(fields) {
        state = await changeAccount(old => {
            if (!old || old.lease !== lease) throw Error("Rename lease expired");
            return {...old,...fields};
        });
    }
    const editOwners = (key,update) => {
        const [bucket,row] = location(key);
        return change(data,projectId,bucket,row,update);
    };
    const take = (key,existing) => editOwners(key, previous => {
        const owners = previous || [];
        return owners.includes(playerId) || (!existing && owners.length) ? owners : owners.concat(playerId);
    });
    const release = key => editOwners(key, owners =>
        owners && owners.includes(playerId) ? owners.filter(id=>id!==playerId) : owners);
    async function actualName() {
        try { return (await names.getName(playerId,false)).data.name || ""; }
        catch(error) { if(statusOf(error)===404) return ""; throw error; }
    }
    const receiptBucket = id => account + "_r_" + id.slice(0,2);
    const record = (id,out) => change(data,projectId,receiptBucket(id),"r_"+id,old=>old || out);
    const readReceipt = async id => {
        const rows=(await data.getPrivateCustomItems(projectId,receiptBucket(id),["r_"+id])).data.results;
        return rows.length ? rows[0].value : null;
    };
    async function finish(op, result) {
        const success = result.status==="ok";
        if (!success && op.cost) await walletHold(context,op,true);
        const remove = success ? op.oldKey : op.key;
        const keep = success ? op.key : op.oldKey;
        if (remove && remove!==keep) await release(remove);
        const revision=op.revision+(success && (op.metered || op.legacyFree) ? 1 : 0);
        const out={...result, protocol:2, revision, cost:revision ? price : 0,
            charged:success ? op.cost : 0};
        if(op.metered) await record(op.id,out);
        await save({tracked:keep?[keep]:[],pending:null,revision});
        return out;
    }
    async function resume(op) {
        if (op.metered) {
            const saved = await readReceipt(op.id);
            if (saved) {
                const keep=saved.status==="ok" ? op.key : op.oldKey;
                await save({pending:null,tracked:keep?[keep]:[],revision:saved.revision});
                return saved;
            }
        }
        // Keep the prior/target names reserved through a lost updateName response.
        const tagged=await actualName();
        if(display(tagged)===op.name) return finish(op,{status:"ok",name:tagged});
        if(canonical(display(tagged))!==op.oldKey) throw Error("Unexpected external name change");
        if(op.key!==op.oldKey && await legacyTaken(data,names,projectId,op.key,playerId))
            return finish(op,{status:"taken"});
        if(!(await take(op.key,false)).includes(playerId)) return finish(op,{status:"taken"});
        if(op.cost && !await walletHold(context,op,false)) return finish(op,{status:"funds"});
        let confirmed;
        try {confirmed=(await names.updateName(playerId,{name:op.name})).data.name;}
        catch(error){if(statusOf(error)===400) return finish(op,{status:"invalid"});throw error;}
        if(!confirmed || display(confirmed)!==op.name) throw Error("Name was not confirmed");
        return finish(op,{status:"ok",name:confirmed});
    }
    try {
        if(state.pending) await resume(state.pending);
        if(billing) {
            const previous=await readReceipt(req.id);
            if(previous) return previous.status==="ok" ? {...previous,name:(await actualName()) || previous.name} : previous;
        }
        const revision=revisionOf(state), cost=revision ? price : 0;
        if(action==="quote") {
            const candidate=(params.name||"").trim();
            if (candidate) {
                if(invalidName(candidate)) return {protocol:2,status:"invalid"};
                const tagged=await actualName();
                if(display(tagged)===candidate) return {protocol:2,status:"unchanged",name:tagged};
                const key=canonical(candidate);
                if(key!==canonical(display(tagged))) {
                    const [bucket,row]=location(key);
                    const rows=(await data.getPrivateCustomItems(projectId,bucket,[row])).data.results;
                    const owners=rows.length ? rows[0].value : [];
                    if((owners.length && !owners.includes(playerId)) || await legacyTaken(data,names,projectId,key,playerId))
                        return {protocol:2,status:"taken"};
                }
            }
            let balance=0;
            if(cost) {
                const rows=(await data.getItems(projectId,playerId,["iap_diamonds_v2"])).data.results;
                balance=rows.length ? rows[0].value : 0;
            }
            return {status:"ok",protocol:2,revision,cost,balance};
        }
        const tagged=await actualName(), oldName=display(tagged), oldKey=canonical(oldName);
        if(oldKey) await take(oldKey,true);
        for(const key of state.tracked || []) if(key!==oldKey) await release(key);
        const current={protocol:2,name:tagged,revision,cost,charged:0};
        if(billing && req.revision!==revision) return await record(req.id,{...current,status:"changed"});
        // The old request format can use the free change but cannot authorize a paid edit.
        if(action==="rename" && revision>0 && oldName!==(params.name||"").trim()) return {...current,status:"update_required"};
        let target=billing?req.name:(params.name||"").trim();
        if(action==="sync") {
            if(oldName) return {...current,status:"ok"};
            if(invalidName(target)) target="User"+playerId.slice(0,12);
        }
        if(invalidName(target)) return {...current,status:"invalid"};
        if(oldName===target) return billing ? await record(req.id,{...current,status:"unchanged"}) : {...current,status:"ok"};
        const op={id:billing?req.id:lease, metered:billing, legacyFree:action==="rename",
            cost:billing?cost:0,revision,oldKey,name:target,key:canonical(target)};
        await save({pending:op,tracked:[oldKey,op.key].filter(Boolean)});
        const result=await resume(op);
        if(action==="sync" && result.status==="taken" && !oldName) {
            const fallback="User"+playerId.slice(0,12);
            if(op.name!==fallback) {
                const next={...op,name:fallback,key:canonical(fallback)};
                await save({pending:next,tracked:[next.key]});
                return await resume(next);
            }
        }
        return result;
    } finally { await save({lease:"",until:0}); }
};
module.exports = async input => {
    const action=input.params.action;
    if(action==="syncV2") return execute({...input,params:{...input.params,action:"sync"}});
    const result=await execute(input);
    // Older Unity Cloud Code clients reject unknown response fields.
    if(action==="sync" || action==="rename") return result.name ? {status:result.status,name:result.name} : {status:result.status};
    return result;
};
module.exports.params = { action:{type:"String",required:true}, name:{type:"String"} };
