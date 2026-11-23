const { DataApi } = require("@unity-services/cloud-save-1.4");
const { PlayerNamesApi } = require("@unity-services/player-names-1.0");

// Release-only reader. An administrator enables one short-lived operator via private Game Data.
module.exports = async ({ params, context }) => {
    const data = new DataApi(context);
    const gate = await data.getPrivateCustomItems(context.projectId, "aj_name_migration_v1", ["operator"]);
    const row = gate.data.results[0];
    if (!row || !context.playerId || row.value.id !== context.playerId || row.value.until <= Date.now())
        throw Error("Migration is closed");
    const ids = params.ids;
    if (!Array.isArray(ids) || ids.length > 64 || !ids.every(id => typeof id === "string" && /^[a-zA-Z0-9_-]{1,64}$/.test(id)))
        throw Error("Invalid batch");
    const api = new PlayerNamesApi(context);
    const entries = [];
    const retry = [];
    let wait = 0;
    for (let i = 0; i < ids.length; i += 8) {
        await Promise.all(ids.slice(i, i + 8).map(async id => {
            try {
                const tagged = (await api.getName(id, false)).data.name;
                if (!tagged) return;
                const name = tagged.replace(/#[0-9]+$/, "").normalize("NFKC").toLowerCase();
                let hash = 0;
                let key = "n";
                for (let j = 0; j < name.length; j++) {
                    const unit = name.charCodeAt(j);
                    key += unit.toString(16).padStart(4, "0");
                    hash = (Math.imul(hash, 31) + unit) >>> 0;
                }
                entries.push({ bucket: (hash % 256).toString(16), key, id });
            } catch (error) {
                if (error.response && error.response.status === 404) return;
                if (error.response && error.response.status === 429) {
                    retry.push(id);
                    wait = Math.max(wait, Number(error.response.headers["retry-after"]) || 5);
                    return;
                }
                throw error;
            }
        }));
        if (retry.length) { retry.push(...ids.slice(i + 8)); break; }
    }
    return { entries, retry, wait };
};
module.exports.params = { ids: {type:"JSON", required:true} };
