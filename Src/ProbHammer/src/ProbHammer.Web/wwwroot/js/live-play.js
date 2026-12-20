const CASUALTY_STORAGE_KEY = 'probhammer.livePlay.casualties';
// Unit-level status maps, keyed by unit index alone.
const HALF_STRENGTH_STORAGE_KEY = 'probhammer.livePlay.halfStrength';
const BATTLESHOCKED_STORAGE_KEY = 'probhammer.livePlay.battleShocked';
// Condition activations: "{unitIndex}::{abilityName}" -> {conditions: [text], choices: {group: [option]}}.
const ACTIVATION_STORAGE_KEY = 'probhammer.livePlay.activations';
// The import the stored state above belongs to (see resetStateForNewImport).
const IMPORT_ID_STORAGE_KEY = 'probhammer.livePlay.importId';

// Selection and keyword filters survive unit re-renders and paging, but not a page reload.
const deselectedByUnit = new Map();
const activeKeywordFilters = new Set();

let currentUnitIndex = 0;
// The casualty key whose stepper is open, reopened after its unit re-renders.
let openStepperKey = null;
// The rule sheet's entries, innermost last; each is the hidden panel its content was moved out of.
const sheetStack = [];
// An Apply control changed while the rule sheet was open; synced once the sheet closes.
let sheetDirty = false;

document.addEventListener('DOMContentLoaded', () => {
    resetStateForNewImport();
    document.querySelectorAll('.unit-block').forEach(initUnitBlock);
    initPaging();
    initSwipe();
    initPhaseTurnTracker();
    initRuleSheet();
    initArmySheet();
    refreshArmyKeywordFilters();
    void syncLivePlayState();
});

// Drops stored game state recorded for a different import. State with no recorded import is kept.
function resetStateForNewImport() {
    const importId = document.querySelector('.live-play-page')?.dataset.importId;
    if (!importId) return;

    const storedId = localStorage.getItem(IMPORT_ID_STORAGE_KEY);
    if (storedId && storedId !== importId) {
        [CASUALTY_STORAGE_KEY, HALF_STRENGTH_STORAGE_KEY, BATTLESHOCKED_STORAGE_KEY, ACTIVATION_STORAGE_KEY]
            .forEach(key => localStorage.removeItem(key));
    }
    localStorage.setItem(IMPORT_ID_STORAGE_KEY, importId);
}

// ---- Paging ----

function unitBlocks() {
    return [...document.querySelectorAll('.unit-pages > .unit-block')];
}

function indexFromHash() {
    const match = /^#unit-(\d+)$/.exec(location.hash);
    const index = match ? Number(match[1]) - 1 : 0;
    return index >= 0 && index < unitBlocks().length ? index : 0;
}

function initPaging() {
    document.querySelector('.unit-pages')?.classList.add('paging-ready');
    document.querySelector('.unit-bar-prev')?.addEventListener('click', () => showUnit(currentUnitIndex - 1));
    document.querySelector('.unit-bar-next')?.addEventListener('click', () => showUnit(currentUnitIndex + 1));
    window.addEventListener('hashchange', () => showUnit(indexFromHash()));
    showUnit(indexFromHash(), false);
}

function showUnit(index, scrollToTop = true) {
    const blocks = unitBlocks();
    if (index < 0 || index >= blocks.length) return;

    const changed = index !== currentUnitIndex;
    const forward = index > currentUnitIndex;
    currentUnitIndex = index;
    blocks.forEach((block, i) => block.classList.toggle('is-current', i === index));
    if (changed) closeOpenStepper();

    const block = blocks[index];
    document.querySelector('.unit-bar-name').textContent = block.dataset.unitName;
    document.querySelector('.unit-bar-position').textContent = `${index + 1} of ${blocks.length}`;
    document.querySelector('.unit-bar-prev').disabled = index === 0;
    document.querySelector('.unit-bar-next').disabled = index === blocks.length - 1;

    const hash = `#unit-${index + 1}`;
    if (location.hash !== hash) history.replaceState(null, '', hash);
    if (changed && scrollToTop) window.scrollTo(0, 0);
    if (changed && scrollToTop) slideIn(block, forward);
}

// The incoming unit slides in from the side it was paged towards.
function slideIn(block, forward) {
    if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;
    block.animate(
        [{transform: `translateX(${forward ? 100 : -100}%)`}, {transform: 'none'}],
        {duration: 500, easing: 'ease-out'});
}

// A clearly horizontal swipe pages, unless it starts at a screen edge (the browser's own back
// gesture) or on content that scrolls horizontally.
function initSwipe() {
    const pages = document.querySelector('.unit-pages');
    if (!pages) return;
    const edge = 24;
    let start = null;

    pages.addEventListener('touchstart', event => {
        const touch = event.touches[0];
        start = event.touches.length === 1
        && touch.clientX > edge && touch.clientX < window.innerWidth - edge
        && !inHorizontalScroller(event.target, pages)
            ? {x: touch.clientX, y: touch.clientY}
            : null;
    }, {passive: true});

    pages.addEventListener('touchend', event => {
        if (!start || document.querySelector('dialog[open]')) return;
        const touch = event.changedTouches[0];
        const dx = touch.clientX - start.x;
        const dy = touch.clientY - start.y;
        start = null;
        if (Math.abs(dx) > 60 && Math.abs(dx) > 2 * Math.abs(dy)) {
            showUnit(currentUnitIndex + (dx < 0 ? 1 : -1));
        }
    }, {passive: true});
}

function inHorizontalScroller(el, stopAt) {
    for (let node = el; node && node !== stopAt; node = node.parentElement) {
        const overflowX = getComputedStyle(node).overflowX;
        if ((overflowX === 'auto' || overflowX === 'scroll') && node.scrollWidth > node.clientWidth) return true;
    }
    return false;
}

// ---- Phase/turn tracker ----

function initPhaseTurnTracker() {
    const toggle = document.querySelector('.phase-turn-toggle');
    toggle?.addEventListener('click', () => {
        void syncPhaseTurn(toggle.dataset.turn === 'mine' ? 'theirs' : 'mine', activePhase());
    });
    document.querySelectorAll('.phase-turn-cell').forEach(cell => {
        cell.addEventListener('click', () => {
            void syncPhaseTurn(toggle?.dataset.turn ?? 'mine', cell.dataset.phase);
        });
    });
}

function activePhase() {
    return document.querySelector('.phase-turn-cell.is-active')?.dataset.phase ?? 'command';
}

function setPhaseTurnControls(turn, phase) {
    const toggle = document.querySelector('.phase-turn-toggle');
    if (toggle) {
        toggle.dataset.turn = turn;
        toggle.textContent = turn === 'mine' ? 'My Turn' : 'Their Turn';
    }
    document.querySelectorAll('.phase-turn-cell').forEach(cell => {
        const matches = cell.dataset.phase === phase;
        cell.classList.toggle('is-active', matches);
        cell.setAttribute('aria-pressed', matches ? 'true' : 'false');
    });
}

// Every unit block re-renders from the new selection; only the response's forced sections take the
// server's open state.
async function syncPhaseTurn(turn, phase) {
    setPhaseTurnControls(turn, phase);
    return postState({...buildLivePlayState(), phaseTurnAdjustment: {turn, phase}});
}

// ---- Unit blocks ----

function initUnitBlock(unitEl) {
    initSteppers(unitEl);
    initCasualtyReset(unitEl);
    initStatusGlyphControls(unitEl);
    initWeaponToggles(unitEl);
    unitEl.querySelectorAll('.apply-choice').forEach(updateChoiceCap);
    initUnitSelection(unitEl);
}

// Tapping a weapon's name unfolds or folds its contribution lines.
function initWeaponToggles(unitEl) {
    unitEl.querySelectorAll('.weapon-name-toggle').forEach(button => {
        button.addEventListener('click', () => setWeaponExpanded(button.closest('tbody'), !button.closest('tbody').classList.contains('is-expanded')));
    });
}

function setWeaponExpanded(group, expanded) {
    group.classList.toggle('is-expanded', expanded);
    group.querySelector('.weapon-name-toggle')?.setAttribute('aria-expanded', String(expanded));
}

// A weapon group's identity across re-renders: its name, numbered among same-named groups.
function weaponKeys(unitEl) {
    const seen = new Map();
    return [...unitEl.querySelectorAll('tbody[data-weapon-id]')].map(group => {
        const name = group.querySelector('.weapon-name-text')?.textContent.trim() ?? '';
        const n = (seen.get(name) ?? 0) + 1;
        seen.set(name, n);
        return [group, `${name}#${n}`];
    });
}

// The count button opens its stepper strip; one strip is open at a time page-wide.
function initSteppers(unitEl) {
    unitEl.querySelectorAll('.count-btn').forEach(button => {
        button.addEventListener('click', event => {
            event.stopPropagation();
            const key = button.dataset.stepper;
            if (openStepperKey === key) closeOpenStepper();
            else openStepper(unitEl, key);
        });
    });
    unitEl.querySelectorAll('.casualty-btn').forEach(button => {
        button.addEventListener('click', event => {
            event.stopPropagation();
            if (button.disabled) return;

            const remaining = Number(button.dataset.remaining);
            const initial = Number(button.dataset.initial);
            const stored = getStoredCasualties();
            stored[button.dataset.casualtyKey] = button.classList.contains('casualty-inc')
                ? Math.min(initial, remaining + 1)
                : Math.max(0, remaining - 1);
            setStoredCasualties(stored);
            void syncLivePlayState();
        });
    });
}

function openStepper(unitEl, key) {
    closeOpenStepper();
    const strip = unitEl.querySelector(`.casualty-stepper[data-stepper-for="${CSS.escape(key)}"]`);
    if (!strip) return;
    strip.hidden = false;
    unitEl.querySelector(`.count-btn[data-stepper="${CSS.escape(key)}"]`)?.setAttribute('aria-expanded', 'true');
    openStepperKey = key;
}

function closeOpenStepper() {
    document.querySelectorAll('.casualty-stepper:not([hidden])').forEach(strip => {
        strip.hidden = true;
    });
    document.querySelectorAll('.count-btn[aria-expanded="true"]').forEach(button => {
        button.setAttribute('aria-expanded', 'false');
    });
    openStepperKey = null;
}

function initStatusGlyphControls(unitEl) {
    const halfStrengthBtn = unitEl.querySelector('button.status-glyph-halfstrength');
    halfStrengthBtn?.addEventListener('click', () => {
        toggleStoredUnitFlag(HALF_STRENGTH_STORAGE_KEY, halfStrengthBtn.dataset.unitIndex);
        void syncLivePlayState();
    });

    const battleShockBtn = unitEl.querySelector('.status-glyph-battleshock');
    battleShockBtn?.addEventListener('click', () => {
        toggleStoredUnitFlag(BATTLESHOCKED_STORAGE_KEY, battleShockBtn.dataset.unitIndex);
        void syncLivePlayState();
    });
}

function toggleStoredUnitFlag(storageKey, unitIndex) {
    const stored = readJsonMap(storageKey);
    stored[unitIndex] = !stored[unitIndex];
    writeJsonMap(storageKey, stored);
}

// Resets every model-line of this unit to its initial count, then prunes those entries once the
// sync has succeeded.
function initCasualtyReset(unitEl) {
    const button = unitEl.querySelector('.casualty-reset-btn');
    if (!button) return;

    button.addEventListener('click', async () => {
        if (button.disabled) return;
        if (!confirm('Reset all casualties for this unit? This cannot be undone.')) return;

        const keysToReset = new Map();
        unitEl.querySelectorAll('.casualty-btn').forEach(btn => {
            keysToReset.set(btn.dataset.casualtyKey, Number(btn.dataset.initial));
        });
        if (keysToReset.size === 0) return;

        const stored = getStoredCasualties();
        keysToReset.forEach((initialValue, key) => {
            stored[key] = initialValue;
        });
        setStoredCasualties(stored);

        if (!await syncLivePlayState()) return;

        const afterReset = getStoredCasualties();
        keysToReset.forEach((_, key) => {
            delete afterReset[key];
        });
        setStoredCasualties(afterReset);
    });
}

// ---- Stored state and sync ----

function readJsonMap(storageKey) {
    try {
        return JSON.parse(localStorage.getItem(storageKey) || '{}');
    } catch {
        return {};
    }
}

function writeJsonMap(storageKey, map) {
    localStorage.setItem(storageKey, JSON.stringify(map));
}

function getStoredCasualties() {
    return readJsonMap(CASUALTY_STORAGE_KEY);
}

function setStoredCasualties(map) {
    writeJsonMap(CASUALTY_STORAGE_KEY, map);
}

// Reverses LivePlayModel.CasualtyKey; null for a malformed key.
function parseCasualtyKey(key) {
    const parts = key.split('::');
    if (parts.length !== 3 && parts.length !== 4) return null;

    const unitIndex = Number(parts[0]);
    if (Number.isNaN(unitIndex)) return null;

    const loadoutIndex = parts.length === 4 ? Number(parts[3]) : -1;
    return {
        unitIndex,
        componentName: parts[1],
        statlineName: parts[2],
        loadoutIndex: Number.isNaN(loadoutIndex) ? -1 : loadoutIndex
    };
}

function buildCasualtyAdjustments() {
    return Object.entries(getStoredCasualties())
        .map(([key, remainingCount]) => {
            const coordinate = parseCasualtyKey(key);
            return coordinate ? {coordinate, remainingCount} : null;
        })
        .filter(entry => entry !== null);
}

function buildStatusAdjustments() {
    const halfStrength = readJsonMap(HALF_STRENGTH_STORAGE_KEY);
    const battleShocked = readJsonMap(BATTLESHOCKED_STORAGE_KEY);
    const unitIndexes = new Set([...Object.keys(halfStrength), ...Object.keys(battleShocked)]);

    return [...unitIndexes].map(key => ({
        unitIndex: Number(key),
        isHalfStrength: Boolean(halfStrength[key]),
        isBattleShocked: Boolean(battleShocked[key])
    }));
}

function buildActivationAdjustments() {
    return Object.entries(readJsonMap(ACTIVATION_STORAGE_KEY))
        .map(([key, value]) => {
            const separator = key.indexOf('::');
            const unitIndex = Number(key.slice(0, separator));
            if (separator < 0 || Number.isNaN(unitIndex)) return null;
            return {
                unitIndex,
                abilityName: key.slice(separator + 2),
                conditions: value?.conditions ?? [],
                choices: value?.choices ?? {}
            };
        })
        .filter(entry => entry !== null);
}

function buildLivePlayState() {
    return {
        casualtyAdjustments: buildCasualtyAdjustments(),
        statusAdjustments: buildStatusAdjustments(),
        activationAdjustments: buildActivationAdjustments()
    };
}

// The server is stateless, so every sync posts the whole recorded state. No request when nothing
// is recorded. Returns whether the sync completed.
async function syncLivePlayState() {
    const state = buildLivePlayState();
    if (Object.values(state).every(adjustments => adjustments.length === 0)) return true;
    return postState(state);
}

async function postState(body) {
    let response;
    try {
        response = await fetch('/api/live-play/casualties', {
            method: 'POST',
            headers: {'Content-Type': 'application/json'},
            body: JSON.stringify(body)
        });
    } catch {
        return false;
    }
    if (!response.ok) return false;

    const {fragments, forcedSections} = await response.json();
    const forced = new Set(forcedSections || []);
    Object.entries(fragments).forEach(([unitIndex, html]) => swapUnitBlock(unitIndex, html, forced));
    refreshArmyKeywordFilters();
    return true;
}

// Replaces one unit block with its re-rendered markup. Each section keeps its open/closed state
// unless the response forces it; the shown unit and an open stepper carry over.
function swapUnitBlock(unitIndex, html, forcedSections) {
    const oldEl = document.querySelector(`.unit-block[data-unit-index="${unitIndex}"]`);
    if (!oldEl) return;

    const sectionOpen = new Map(
        [...oldEl.querySelectorAll('details.lp-section')].map(details => [details.dataset.section, details.open]));

    const template = document.createElement('template');
    template.innerHTML = html.trim();
    const newEl = template.content.firstElementChild;
    if (!newEl) return;

    const expandedWeapons = new Set(weaponKeys(oldEl)
        .filter(([group]) => group.classList.contains('is-expanded')).map(([, key]) => key));
    weaponKeys(newEl).forEach(([group, key]) => {
        if (expandedWeapons.has(key)) setWeaponExpanded(group, true);
    });
    newEl.classList.toggle('is-current', oldEl.classList.contains('is-current'));
    newEl.querySelectorAll('details.lp-section').forEach(details => {
        const section = details.dataset.section;
        if (!forcedSections.has(section) && sectionOpen.has(section)) details.open = sectionOpen.get(section);
    });

    oldEl.replaceWith(newEl);
    initUnitBlock(newEl);
    refreshArmyUnitRow(newEl);

    if (openStepperKey && newEl.querySelector(`[data-stepper-for="${CSS.escape(openStepperKey)}"]`)) {
        openStepper(newEl, openStepperKey);
    }
}

// ---- Selection ----

// Each unit keeps one Set of deselected select-keys (LivePlayModel.SelectKey); empty means all
// selected. Drives the run stats and the weapon rows, never the abilities.
function initUnitSelection(unitEl) {
    const unitIndex = unitEl.dataset.unitIndex;
    const deselected = deselectedByUnit.get(unitIndex) ?? new Set();
    deselectedByUnit.set(unitIndex, deselected);

    const entries = [...unitEl.querySelectorAll('.statline-entry')];
    const clearBtn = unitEl.querySelector('.clear-filter-btn');
    const loadoutToggles = entryEl => [...entryEl.querySelectorAll(':scope > .loadout-breakdown .loadout-toggle')];

    // A click on a button inside a row (count, provenance tile) is that button's, not the row's.
    const onRowClick = (row, handler) => row.addEventListener('click', event => {
        if (event.target.closest('button')) return;
        handler();
        refresh();
    });

    entries.forEach(entryEl => {
        const singleToggle = entryEl.querySelector(':scope > .statline-toggle');
        const groupHeader = entryEl.querySelector(':scope > .statline-toggle-group');
        const loadouts = loadoutToggles(entryEl);

        if (singleToggle) onRowClick(singleToggle, () => toggleKey(singleToggle.dataset.selectKey));

        if (groupHeader) {
            // Selects every loadout unless all already are, in which case it deselects them all.
            onRowClick(groupHeader, () => {
                const allSelected = loadouts.every(li => !deselected.has(li.dataset.selectKey));
                loadouts.forEach(li => {
                    if (allSelected) deselected.add(li.dataset.selectKey);
                    else deselected.delete(li.dataset.selectKey);
                });
            });
            loadouts.forEach(li => onRowClick(li, () => toggleKey(li.dataset.selectKey)));
        }
    });

    // Inside the Models <summary>, so it must not also toggle the section.
    clearBtn?.addEventListener('click', event => {
        event.preventDefault();
        deselected.clear();
        refresh();
    });

    function toggleKey(key) {
        if (!key) return;
        if (deselected.has(key)) deselected.delete(key);
        else deselected.add(key);
    }

    function refresh() {
        updateIndicators();
        updateRunCollapse();
        recomputeWeaponSections();
        if (clearBtn) clearBtn.hidden = deselected.size === 0;
    }

    function entryState(entryEl) {
        const singleToggle = entryEl.querySelector(':scope > .statline-toggle');
        if (singleToggle) {
            return {
                toggle: singleToggle,
                loadouts: [],
                state: deselected.has(singleToggle.dataset.selectKey) ? 'deselected' : 'selected'
            };
        }

        const loadouts = loadoutToggles(entryEl);
        const selectedCount = loadouts.filter(li => !deselected.has(li.dataset.selectKey)).length;
        const state = selectedCount === 0 ? 'deselected' : selectedCount === loadouts.length ? 'selected' : 'partial';
        return {toggle: entryEl.querySelector(':scope > .statline-toggle-group'), loadouts, state};
    }

    function updateIndicators() {
        entries.forEach(entryEl => {
            const {toggle, loadouts, state} = entryState(entryEl);
            if (!toggle) return;
            loadouts.forEach(li => setState(li, deselected.has(li.dataset.selectKey) ? 'deselected' : 'selected'));
            setState(toggle, state);
        });
    }

    function setState(el, state) {
        el.classList.remove('select-selected', 'select-deselected', 'select-partial');
        el.classList.add(`select-${state}`);
    }

    // A run's stats hide once it is fully dead (server-rendered data-dead) or every entry in it is
    // fully deselected.
    function updateRunCollapse() {
        unitEl.querySelectorAll('.models-run[data-run-index]').forEach(run => {
            const runEntries = [...run.querySelectorAll('.statline-entry')];
            const allDeselected = runEntries.length > 0 && runEntries.every(e => entryState(e).state === 'deselected');
            run.classList.toggle('run-collapsed', run.dataset.dead === 'true' || allDeselected);
        });
    }

    function recomputeWeaponSections() {
        ['ranged', 'melee'].forEach(kind => {
            const section = unitEl.querySelector(`[data-section="${kind}"]`);
            if (!section) return;

            let sectionChanged = false;
            section.querySelectorAll('tbody[data-weapon-id]').forEach(row => {
                if (recomputeWeaponRow(row)) sectionChanged = true;
            });

            const badge = section.querySelector(':scope > summary .filtered-badge');
            if (badge) badge.hidden = !sectionChanged;
        });
    }

    // Groups the row's contribution lines by GroupKey: a merged line stays shown while any of its
    // raw siblings is selected, counting only those; a group with no merged line shows its selected
    // raw lines. A line's ability lines follow it. Returns whether the row's visibility or total
    // differs from its unfiltered rendering.
    function recomputeWeaponRow(row) {
        const lines = [...row.querySelectorAll('.contribution')];
        if (lines.length === 0) return false;
        const abilityLinesOf = line => [...row.querySelectorAll(`.contribution-ability.row-bound[data-parent-line="${line.dataset.lineId}"]`)];

        const groups = new Map();
        lines.forEach(line => {
            const key = line.dataset.groupKey;
            if (!groups.has(key)) groups.set(key, []);
            groups.get(key).push(line);
        });

        let sum = 0;
        let selectedModels = 0;
        let anySelected = false;
        let numericOk = true;
        let rowBoundSum = 0;

        groups.forEach(linesInGroup => {
            const merged = linesInGroup.find(l => l.dataset.merged === 'true');
            const raw = linesInGroup.filter(l => l.dataset.merged !== 'true');
            const selectedRaw = raw.filter(l => !deselected.has(l.dataset.selectKey));
            const allSelected = raw.length > 0 && selectedRaw.length === raw.length;

            if (merged) {
                merged.classList.toggle('selection-excluded', selectedRaw.length === 0);
                raw.forEach(l => l.classList.add('selection-excluded'));
                const count = allSelected
                    ? Number(merged.dataset.count)
                    : selectedRaw.reduce((n, l) => n + (Number(l.dataset.count) || 0), 0);
                setLineCount(merged, count, scaleDice(merged.dataset.perModel, count));
                abilityLinesOf(merged).forEach(a => setLineCount(a, count, String(count * (Number(a.dataset.amount) || 0))));
            } else {
                raw.forEach(l => l.classList.toggle('selection-excluded', !selectedRaw.includes(l)));
            }
            linesInGroup.forEach(l => abilityLinesOf(l)
                .forEach(a => a.classList.toggle('selection-excluded', l.classList.contains('selection-excluded'))));

            if (selectedRaw.length > 0) anySelected = true;
            selectedRaw.forEach(l => {
                const value = parseInt(l.dataset.subtotalValue, 10);
                if (Number.isNaN(value)) numericOk = false;
                else sum += value;
                selectedModels += Number(l.dataset.count) || 0;
                abilityLinesOf(l).forEach(a => {
                    rowBoundSum += Number(a.dataset.amountTotal) || 0;
                });
            });
        });

        const baseSum = sum;
        sum += rowBoundSum;
        row.querySelectorAll('.contribution-ability.group-wide').forEach(abilityLine => {
            const amount = Number(abilityLine.dataset.amount) || 0;
            sum += amount * selectedModels;
            setLineCount(abilityLine, selectedModels, String(amount * selectedModels));
        });

        row.classList.toggle('selection-excluded', !anySelected);

        // The A cell and its provenance totals follow the selection; with nothing deselected, or a
        // dice-based value, they keep the server's numbers.
        const cell = row.querySelector('.weapon-attacks-value');
        const number = cell?.querySelector('.weapon-attacks-number');
        const provOriginal = cell?.querySelector('[data-prov-original]') ?? findProvenanceSpan(cell, 'data-prov-original');
        const provTotal = cell?.querySelector('[data-prov-total]') ?? findProvenanceSpan(cell, 'data-prov-total');
        if (!number) return !anySelected;
        if (row.dataset.originalTotal === undefined) {
            row.dataset.originalTotal = number.textContent;
            if (provOriginal) row.dataset.originalBase = provOriginal.textContent;
        }
        const useServer = deselected.size === 0 || !numericOk;
        if (anySelected) {
            number.textContent = useServer ? row.dataset.originalTotal : String(sum);
            if (provTotal) provTotal.textContent = number.textContent;
            if (provOriginal) provOriginal.textContent = useServer ? row.dataset.originalBase : String(baseSum);
        }

        return !anySelected || number.textContent !== row.dataset.originalTotal;
    }

    refresh();
}

function setLineCount(line, count, subtotal) {
    line.querySelectorAll('.contribution-count').forEach(c => {
        c.textContent = String(count);
    });
    const cell = line.querySelector('.contribution-subtotal');
    if (cell) cell.textContent = subtotal;
}

// count × a per-model Attacks value: a number, or a dice expression such as D6 or 2D3.
function scaleDice(perModel, count) {
    if (/^\d+$/.test(perModel)) return String(Number(perModel) * count);
    const dice = /^(\d*)D(\d+)$/i.exec(perModel);
    return dice ? `${(Number(dice[1]) || 1) * count}D${dice[2]}` : `${count}×${perModel}`;
}

// While a provenance panel's content sits in the rule sheet, its spans are found there.
function findProvenanceSpan(cell, attribute) {
    const panelId = cell?.querySelector('[data-sheet-target]')?.dataset.sheetTarget;
    if (!panelId || sheetStack.at(-1)?.id !== panelId) return null;
    return document.querySelector(`.rule-sheet-body [${attribute}]`);
}

// ---- Condition controls ----

function updateChoiceCap(choice) {
    const checkboxes = [...choice.querySelectorAll('input[type="checkbox"]')];
    if (checkboxes.length === 0) return;
    const full = checkboxes.filter(c => c.checked).length >= Number(choice.dataset.max);
    checkboxes.forEach(c => {
        c.disabled = full && !c.checked;
    });
}

function recordActivation(input) {
    const key = `${input.dataset.unitIndex}::${input.dataset.ability}`;
    const stored = readJsonMap(ACTIVATION_STORAGE_KEY);
    const entry = stored[key] ?? {conditions: [], choices: {}};
    entry.conditions ??= [];
    entry.choices ??= {};

    if (input.dataset.condition !== undefined) {
        const condition = input.dataset.condition;
        entry.conditions = entry.conditions.filter(c => c !== condition);
        if (input.checked) entry.conditions.push(condition);
    } else {
        const group = input.dataset.group;
        const option = Number(input.dataset.option);
        if (input.type === 'radio') {
            entry.choices[group] = option < 0 ? [] : [option];
        } else {
            const selected = (entry.choices[group] ?? []).filter(o => o !== option);
            entry.choices[group] = input.checked ? [...selected, option] : selected;
        }
        if (entry.choices[group].length === 0) delete entry.choices[group];
    }

    // Kept even when empty, so the sync still names this unit and the server re-renders it.
    stored[key] = entry;
    writeJsonMap(ACTIVATION_STORAGE_KEY, stored);
}

// ---- Rule sheet ----

// Every [data-sheet-target] trigger opens its hidden panel in the bottom sheet. The panel's content
// is moved into the sheet and back out on close, so its ids and Apply inputs stay unique.
function initRuleSheet() {
    const sheet = document.querySelector('dialog.rule-sheet');
    if (!sheet) return;

    document.addEventListener('click', event => {
        const trigger = event.target.closest('[data-sheet-target]');
        if (!trigger) return;
        const panel = document.getElementById(trigger.dataset.sheetTarget);
        if (!panel) return;
        event.preventDefault();
        if (sheet.open) {
            // The sheet never shrinks while drilling down, so a shorter reference doesn't jump.
            sheet.style.minHeight = `${sheet.offsetHeight}px`;
            returnSheetContent();
            showInSheet(panel);
        } else {
            sheetStack.length = 0;
            showInSheet(panel);
            sheet.showModal();
            // Focus the body, not ✕, so touch devices don't draw a focus ring on open.
            const body = sheet.querySelector('.rule-sheet-body');
            body.focus();
            body.scrollTop = 0;
        }
    });

    sheet.querySelector('.rule-sheet-back').addEventListener('click', () => {
        returnSheetContent();
        sheetStack.pop();
        const previous = sheetStack.pop();
        if (previous) showInSheet(previous);
    });
    sheet.querySelector('.rule-sheet-close').addEventListener('click', () => sheet.close());
    // A click landing on the dialog itself, not its content, is on the backdrop.
    sheet.addEventListener('click', event => {
        if (event.target === sheet) sheet.close();
    });

    sheet.addEventListener('change', event => {
        const input = event.target.closest('.apply-input');
        if (!input) return;
        recordActivation(input);
        const choice = input.closest('.apply-choice');
        if (choice) updateChoiceCap(choice);
        sheetDirty = true;
    });

    sheet.addEventListener('close', () => {
        returnSheetContent();
        sheetStack.length = 0;
        sheet.style.minHeight = '';
        if (sheetDirty) {
            sheetDirty = false;
            void syncLivePlayState();
        }
    });
}

function showInSheet(panel) {
    const sheet = document.querySelector('dialog.rule-sheet');
    const body = sheet.querySelector('.rule-sheet-body');
    const title = panel.querySelector(':scope > .rule-popover-title');
    sheet.querySelector('.rule-sheet-heading').innerHTML = title ? title.innerHTML : '';
    [...panel.childNodes].filter(node => node !== title).forEach(node => body.appendChild(node));
    sheetStack.push(panel);
    sheet.querySelector('.rule-sheet-back').hidden = sheetStack.length < 2;
    body.scrollTop = 0;
}

function returnSheetContent() {
    const panel = sheetStack.at(-1);
    const body = document.querySelector('.rule-sheet-body');
    if (!panel || !body) return;
    [...body.childNodes].forEach(node => panel.appendChild(node));
}

// ---- Army Sheet and keyword filter ----

function initArmySheet() {
    const sheet = document.querySelector('dialog.army-sheet');
    if (!sheet) return;

    document.querySelector('.unit-bar-title')?.addEventListener('click', () => {
        sheet.querySelectorAll('.army-unit-row').forEach(row => {
            const current = Number(row.dataset.unitIndex) === Number(unitBlocks()[currentUnitIndex]?.dataset.unitIndex);
            row.classList.toggle('is-current', current);
            if (current) row.setAttribute('aria-current', 'true');
            else row.removeAttribute('aria-current');
        });
        sheet.showModal();
        sheet.scrollTop = 0;
    });
    sheet.querySelector('.army-sheet-close')?.addEventListener('click', () => sheet.close());
    sheet.querySelectorAll('.army-unit-row').forEach(row => {
        row.addEventListener('click', () => {
            sheet.close();
            const index = unitBlocks().findIndex(b => b.dataset.unitIndex === row.dataset.unitIndex);
            showUnit(index);
        });
    });
}

// Keeps an Army Sheet row's count and keywords in step with its re-rendered unit block.
function refreshArmyUnitRow(unitEl) {
    const row = document.querySelector(`.army-unit-row[data-unit-index="${unitEl.dataset.unitIndex}"]`);
    if (!row) return;
    row.querySelector('.army-unit-count').textContent = `${unitEl.dataset.alive}/${unitEl.dataset.initial}`;
    const keywords = row.querySelector('.army-unit-keywords');
    if (!keywords) return;
    keywords.innerHTML = '';
    unitEl.querySelectorAll('[data-section="keywords"] .weapon-tag').forEach(chip => {
        const copy = document.createElement('span');
        copy.className = 'weapon-tag';
        copy.textContent = chip.textContent.trim();
        keywords.appendChild(copy);
    });
}

function normalizeKeyword(text) {
    return text.trim().toLowerCase();
}

// Normalized keyword -> first-seen display text, from every unit's Keywords section.
function scanRenderedKeywords() {
    const found = new Map();
    document.querySelectorAll('.unit-block [data-section="keywords"] .weapon-tag').forEach(chip => {
        const text = chip.textContent.trim();
        if (!text) return;
        const key = normalizeKeyword(text);
        if (!found.has(key)) found.set(key, text);
    });
    return found;
}

function renderArmyKeywordChips(keywordMap) {
    const section = document.querySelector('[data-section="army-keywords"]');
    if (!section) return;

    section.hidden = keywordMap.size === 0;
    const container = section.querySelector('.army-keyword-chips');
    if (!container || keywordMap.size === 0) return;

    container.innerHTML = '';
    [...keywordMap.entries()]
        .sort((a, b) => a[0].localeCompare(b[0]))
        .forEach(([key, text]) => {
            const button = document.createElement('button');
            button.type = 'button';
            button.className = 'weapon-tag army-keyword-chip' + (activeKeywordFilters.has(key) ? ' is-active' : '');
            button.setAttribute('aria-pressed', activeKeywordFilters.has(key) ? 'true' : 'false');
            button.textContent = text;
            button.addEventListener('click', () => {
                if (activeKeywordFilters.has(key)) activeKeywordFilters.delete(key);
                else activeKeywordFilters.add(key);
                renderArmyKeywordChips(keywordMap);
                applyKeywordHighlighting();
            });
            container.appendChild(button);
        });
}

// Flags matching chips on the Army Sheet's unit rows and in each unit's own Keywords section,
// never opening a section. Unit rows show their keywords only while a filter is active.
function applyKeywordHighlighting() {
    const filtering = activeKeywordFilters.size > 0;
    document.querySelectorAll('.army-unit-keywords').forEach(list => {
        list.hidden = !filtering;
    });
    document.querySelectorAll('.army-unit-row').forEach(row => {
        row.classList.toggle('is-match', filtering
            && [...row.querySelectorAll('.army-unit-keywords .weapon-tag')]
                .some(chip => activeKeywordFilters.has(normalizeKeyword(chip.textContent))));
    });
    document.querySelectorAll('.unit-block [data-section="keywords"] .weapon-tag, .army-unit-keywords .weapon-tag')
        .forEach(chip => {
            chip.classList.toggle('weapon-tag-flagged', activeKeywordFilters.has(normalizeKeyword(chip.textContent)));
        });
}

// Scan, prune filters whose keyword no longer exists, then re-render and re-flag.
function refreshArmyKeywordFilters() {
    const keywordMap = scanRenderedKeywords();
    [...activeKeywordFilters].forEach(key => {
        if (!keywordMap.has(key)) activeKeywordFilters.delete(key);
    });
    renderArmyKeywordChips(keywordMap);
    applyKeywordHighlighting();
}
