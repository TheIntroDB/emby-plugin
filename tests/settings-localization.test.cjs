// SPDX-License-Identifier: GPL-3.0-or-later


const assert = require("node:assert/strict");
const fs = require("node:fs");
const test = require("node:test");
const vm = require("node:vm");
const html = fs.readFileSync("TheIntroDB/Configuration/configPage.html", "utf8");
const englishJson = fs.readFileSync("TheIntroDB/Configuration/locales/en.json", "utf8");
const chineseJson = fs.readFileSync("TheIntroDB/Configuration/locales/zh-CN.json", "utf8");
const js = fs.readFileSync("TheIntroDB/Configuration/configPage.js", "utf8")
    .replace("/* EMBEDDED_LOCALES */ null", () => `{"en":${englishJson},"zh-CN":${chineseJson}}`);
const keys = [...html.matchAll(/data-i18n="([^"]+)"/g)].map((match) => match[1]);

async function setup({host, culture, lang = "", browser = "en-US", fail = false, readSettings, readLibraries, apiStats, hangValidation = false, controllerSource = js} = {}) {
    const nodes = new Map();
    function node() {
        return { style: {}, events: {}, children: [], value: "", textContent: "",
            appendChild(child) { this.children.push(child); },
            addEventListener(event, handler) { this.events[event] = handler; },
            querySelector: get, querySelectorAll() { return []; } };
    }
    function get(selector) {
        if (!nodes.has(selector)) nodes.set(selector, node());
        return nodes.get(selector);
    }
    const messages = new Map(keys.map((key) => [key, {getAttribute: () => key}]));
    let controller;
    let clearUrl;
    let requestedLocale;
    const pageEvents = {};
    const saves = [];
    const loading = { shown: 0, hidden: 0 };
    vm.runInNewContext(controllerSource, {
        define(_deps, factory) { controller = factory(null, null, null, host); },
        window: {},
        document: { createElement: node, documentElement: { lang, getAttribute() { return culture; } } },
        navigator: { language: browser },
        setTimeout() {},
        clearTimeout() {},
        Dashboard: {
            showLoadingMsg() { loading.shown += 1; },
            hideLoadingMsg() { loading.hidden += 1; },
            processPluginConfigurationUpdateResult() {},
        },
        ApiClient: {
            getPluginConfiguration: readSettings,
            getCurrentUserId: () => readLibraries ? "test-user" : "",
            updatePluginConfiguration(_id, config) { saves.push({...config}); return Promise.resolve(); },
            getUrl(url, params) {
                if (url === "TheIntroDB/Settings/Translations") requestedLocale = params.Locale;
                return url;
            },
            ajax(request) {
                if (request.url === "TheIntroDB/Settings/Translations") {
                    if (fail) return Promise.reject(new Error("not available"));
                    const locale = requestedLocale.toLowerCase().replace(/_/g, "-");
                    const filename = /^(zh|zh-cn|zh-sg|zh-hans(?:-.*)?)$/.test(locale) ? "zh-CN" : "en";
                    return Promise.resolve(JSON.parse(fs.readFileSync("TheIntroDB/Configuration/locales/" + filename + ".json", "utf8")));
                }
                if (readLibraries && request.url === "Users/test-user/Views") return readLibraries();
                if (request.url === "TheIntroDB/Validation/ApiKeyStats") {
                    if (hangValidation) return new Promise(() => {});
                    if (apiStats) return Promise.resolve({isValid: true, stats: apiStats});
                }
                clearUrl = request.url;
                return Promise.resolve({ ClearedEntries: 7 });
            }
        }
    });
    controller({querySelector: get, querySelectorAll: () => [...messages.values()], addEventListener(event, handler) { pageEvents[event] = handler; }});
    await new Promise(setImmediate);
    return {messages, get, requestedLocale, pageEvents, saves, loading, get clearUrl() { return clearUrl; }};
}

test("Emby locale overrides the browser, and all localized HTML keys resolve", async () => {
    const cn = await setup({host: { getCurrentLocale: () => "zh_CN" }, lang:"en"});
    const en = await setup({host: { getCurrentLocale: () => "en-US" }, lang:"zh-CN", browser:"zh-CN"});
    assert.equal(cn.requestedLocale, "zh_CN");
    assert.equal(en.requestedLocale, "en-US");
    assert.equal(cn.messages.get("save").textContent, "保存");
    assert.equal(en.messages.get("save").textContent, "Save");
    for (const key of keys) {
        assert.ok(/[\p{Script=Han}]/u.test(cn.messages.get(key).textContent), key);
        assert.notEqual(en.messages.get(key).textContent, key);
    }
    assert.match(html, /href="https:\/\/theintrodb\.org"/);
});
test("culture, document and browser fallbacks, with unsupported locales remaining English", async () => {
    assert.equal((await setup({host:{default:{getCurrentLocale:() => "zh-CN"}}})).messages.get("save").textContent, "保存");
    assert.equal((await setup({host:{getCurrentLocale(){throw Error("unavailable");}}, culture:"zh-Hans-CN"})).messages.get("save").textContent, "保存");
    assert.equal((await setup({lang:"zh-CN"})).messages.get("save").textContent, "保存");
    assert.equal((await setup({browser:"zh-CN"})).messages.get("save").textContent, "保存");
    assert.equal((await setup({lang:"zh-TW", browser:"zh-CN"})).messages.get("save").textContent, "Save");
    assert.equal((await setup({lang:"fr-FR"})).messages.get("save").textContent, "Save");
});
test("localized dynamic message preserves the original cache API route and count", async () => {
    const fixture = await setup({lang:"zh-CN"});
    fixture.get("#ClearNotFoundCache").events.click();
    await new Promise(setImmediate);
    assert.equal(fixture.clearUrl, "TheIntroDB/NotFoundCache/Clear");
    assert.match(fixture.get("#NotFoundCacheStatus").textContent, /已清除 7 条/);
});

test("failed locale requests fall back to the embedded locale and keep the settings controls available", async () => {
    const fixture = await setup({lang: "zh-CN", fail: true});
    assert.equal(fixture.messages.get("save").textContent, "保存");
    assert.equal(typeof fixture.get("#TheIntroDbConfigForm").events.submit, "function");
    fixture.get("#ClearNotFoundCache").events.click();
    assert.equal(fixture.get("#NotFoundCacheStatus").textContent, "正在清除…");
    await new Promise(setImmediate);
    assert.match(fixture.get("#NotFoundCacheStatus").textContent, /^已清除 7 条/);
});

test("locale resource keys and interpolation placeholders stay in sync", () => {
    const load = (locale) => JSON.parse(fs.readFileSync("TheIntroDB/Configuration/locales/" + locale + ".json", "utf8"));
    const en = load("en");
    const cn = load("zh-CN");
    assert.deepEqual(Object.keys(cn).sort(), Object.keys(en).sort());
    const placeholders = (value) => [...value.matchAll(/\{(\w+)\}/g)].map((m) => m[1]).sort();
    for (const key of Object.keys(en)) {
        assert.deepEqual(placeholders(cn[key]), placeholders(en[key]), key);
        assert.ok(en[key].trim() && cn[key].trim(), key);
    }
});

test("Statistics use a translated label or the original readable fallback", async () => {
    const expectedChineseLabel = JSON.parse(fs.readFileSync("TheIntroDB/Configuration/locales/zh-CN.json", "utf8")).stat_total;
    const fixture = await setup({
        lang: "zh-CN", readSettings: () => Promise.resolve({ApiKey: "test-key"}),
        apiStats: {total: 12, cache_hits: 3},
        // Simulate an added statistic before its translation is contributed.
        controllerSource: js.replace('["total", "accepted", "pending"', '["cache_hits", "total", "accepted", "pending"'),
    });
    await fixture.pageEvents.pageshow();
    await new Promise(setImmediate);
    const infoButton = fixture.get("#ApiKeyValidationStatus").children.find((child) => child.events.click);
    infoButton.events.click({preventDefault() {}});
    const grid = fixture.get("#ApiStatsContent").children.at(-1);
    const labels = grid.children.map((card) => card.children[0].textContent);
    assert.ok(labels.includes(expectedChineseLabel));
    assert.ok(labels.includes("Cache Hits"));
});

const submitSelector = 'button[type="submit"]';
const configFormSelector = "#TheIntroDbConfigForm";
function trySave(fixture) {
    let prevented = false;
    fixture.get(configFormSelector).events.submit({preventDefault() { prevented = true; }});
    assert.ok(prevented);
}

test("Save is disabled before loading and waits for the form before submitting", async () => {
    assert.match(html, /<button\b[^>]*type="submit"[^>]*\bdisabled\b/);
    let readCount = 0;
    let finishSettings;
    const settings = new Promise((resolve) => { finishSettings = resolve; });
    const original = {EnableRecap: false, RefreshAfterDays: 45, MaxLookupsPerRun: 750, MarkerRepairIntervalHours: 20};
    const fixture = await setup({
        readSettings: () => { readCount += 1; return settings; },
        // Library enrichment must not block the form.
        readLibraries: () => new Promise(() => {}),
    });
    const button = fixture.get(submitSelector);
    trySave(fixture);
    assert.equal(readCount, 0);
    const load = fixture.pageEvents.pageshow();
    assert.equal(fixture.pageEvents.viewshow(), load);
    await new Promise(setImmediate);
    assert.equal(button.disabled, true);
    trySave(fixture);
    assert.equal(readCount, 1);
    assert.deepEqual(fixture.saves, []);
    finishSettings({...original});
    await load;
    assert.equal(button.disabled, false);
    trySave(fixture);
    await new Promise(setImmediate);
    assert.equal(fixture.saves.length, 1);
    for (const [key, value] of Object.entries(original)) assert.equal(fixture.saves[0][key], value, key);
    // The recent-retry setting is written back like the others; an empty field falls
    // back to the default the model ships with.
    assert.equal(fixture.saves[0].RecentEpisodeRetryDays, 2);
});

test("the recent-retry field saves what the number input shows", async () => {
    const fixture = await setup({readSettings: () => Promise.resolve({})});
    await fixture.pageEvents.pageshow();
    const field = fixture.get("#RecentEpisodeRetryDays");

    // A number input accepts "1e1": parseInt would read that as 1, valueAsNumber as 10.
    field.valueAsNumber = 10;
    trySave(fixture);
    await new Promise(setImmediate);
    assert.equal(fixture.saves[0].RecentEpisodeRetryDays, 10);

    // Out of the documented range: clamped, not handed to TimeSpan.FromDays.
    fixture.saves.length = 0;
    field.valueAsNumber = 5000;
    trySave(fixture);
    await new Promise(setImmediate);
    assert.equal(fixture.saves[0].RecentEpisodeRetryDays, 365);

    // An explicit 0 stays 0: it means "always wait the default", not "use the default 2".
    fixture.saves.length = 0;
    field.valueAsNumber = 0;
    trySave(fixture);
    await new Promise(setImmediate);
    assert.equal(fixture.saves[0].RecentEpisodeRetryDays, 0);
});

test("Slow library enrichment and API key validation do not hold the page open", async () => {
    const fixture = await setup({
        readSettings: () => Promise.resolve({ApiKey: "test-key"}),
        readLibraries: () => new Promise(() => {}),
        hangValidation: true,
    });
    await fixture.pageEvents.pageshow();
    assert.equal(fixture.get(submitSelector).disabled, false);
    assert.ok(fixture.loading.hidden >= 1);
});

test("Failed settings loads leave Save blocked until a later successful load", async () => {
    let shouldFail = true;
    const fixture = await setup({
        readSettings: () => shouldFail
            ? Promise.reject(new Error("offline"))
            : Promise.resolve({RefreshAfterDays: 42}),
        readLibraries: () => Promise.resolve({Items: []}),
    });
    await fixture.pageEvents.pageshow();
    assert.equal(fixture.get(submitSelector).disabled, true);
    trySave(fixture);
    await new Promise(setImmediate);
    assert.deepEqual(fixture.saves, []);
    shouldFail = false;
    await fixture.pageEvents.viewshow();
    assert.equal(fixture.get(submitSelector).disabled, false);
});
