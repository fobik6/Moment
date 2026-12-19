// Global Liquid-Glass Custom Select Enhancer
// Automatically upgrades all <select> elements into borderless Liquid-Glass triggers
// with a floating portal menu on document.body while preserving 100% native DOM/event compatibility.
const ENHANCED_ATTR = "data-glass-select-enhanced";
const instances = new WeakMap();
const activeSelects = new Set();
let initialized = false;
let openInstance = null;
let menuEl = null;
let activeOptionIndex = -1;
const nativeValueDesc = Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype, "value");
const nativeIndexDesc = Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype, "selectedIndex");
const CHEVRON_SVG = `<svg class="glass-select-chevron" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><polyline points="6 9 12 15 18 9"></polyline></svg>`;
const CHECK_SVG = `<svg class="glass-select-check" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><polyline points="20 6 9 17 4 12"></polyline></svg>`;
function getSelectedLabel(select) {
    const opt = select.options[select.selectedIndex];
    if (opt)
        return opt.textContent?.trim() ?? "";
    return select.options[0]?.textContent?.trim() ?? "";
}
function syncTrigger(inst) {
    const { select, trigger, labelEl } = inst;
    labelEl.textContent = getSelectedLabel(select);
    trigger.disabled = select.disabled;
    trigger.classList.toggle("is-disabled", select.disabled);
    const title = select.getAttribute("title") || select.getAttribute("aria-label") || "";
    if (title) {
        trigger.setAttribute("title", title);
        trigger.setAttribute("aria-label", title);
    }
    if (select.hidden || select.style.display === "none") {
        trigger.style.display = "none";
    }
    else {
        trigger.style.display = "";
    }
}
function closeMenu(restoreFocus = false) {
    const prev = openInstance;
    if (menuEl) {
        menuEl.classList.remove("is-open");
        const toRemove = menuEl;
        menuEl = null;
        window.setTimeout(() => {
            if (toRemove.parentNode)
                toRemove.parentNode.removeChild(toRemove);
        }, 160);
    }
    if (prev) {
        prev.trigger.classList.remove("is-open");
        prev.trigger.setAttribute("aria-expanded", "false");
        openInstance = null;
        activeOptionIndex = -1;
        if (restoreFocus && prev.trigger.isConnected) {
            prev.trigger.focus();
        }
    }
}
function positionMenu(trigger, menu) {
    const rect = trigger.getBoundingClientRect();
    const vw = window.innerWidth;
    const vh = window.innerHeight;
    const gap = 6;
    const margin = 10;
    const minWidth = Math.max(rect.width, 140);
    menu.style.minWidth = `${Math.round(minWidth)}px`;
    menu.style.maxWidth = `${Math.max(240, Math.min(420, vw - margin * 2))}px`;
    // Measure natural height after attaching
    const menuRect = menu.getBoundingClientRect();
    const menuHeight = Math.min(menuRect.height || 260, 320);
    const menuWidth = Math.max(minWidth, menuRect.width);
    const spaceBelow = vh - rect.bottom - margin;
    const spaceAbove = rect.top - margin;
    const openAbove = spaceBelow < menuHeight && spaceAbove > spaceBelow;
    let top;
    if (openAbove) {
        top = Math.max(margin, rect.top - menuHeight - gap);
        menu.classList.add("is-above");
        menu.classList.remove("is-below");
    }
    else {
        top = Math.min(vh - margin - menuHeight, rect.bottom + gap);
        menu.classList.add("is-below");
        menu.classList.remove("is-above");
    }
    let left = rect.left;
    if (left + menuWidth > vw - margin) {
        left = Math.max(margin, rect.right - menuWidth);
    }
    if (left < margin) {
        left = margin;
    }
    menu.style.top = `${Math.round(top)}px`;
    menu.style.left = `${Math.round(left)}px`;
}
function highlightOption(index) {
    if (!menuEl)
        return;
    const items = Array.from(menuEl.querySelectorAll(".glass-select-option:not(:disabled)"));
    if (!items.length)
        return;
    const clamped = ((index % items.length) + items.length) % items.length;
    activeOptionIndex = clamped;
    items.forEach((btn, i) => {
        const active = i === clamped;
        btn.classList.toggle("is-highlighted", active);
        if (active) {
            btn.scrollIntoView({ block: "nearest" });
        }
    });
}
function selectOptionValue(inst, value) {
    const { select } = inst;
    const changed = select.value !== value;
    if (nativeValueDesc?.set) {
        nativeValueDesc.set.call(select, value);
    }
    else {
        select.value = value;
    }
    syncTrigger(inst);
    closeMenu(true);
    if (changed) {
        select.dispatchEvent(new Event("input", { bubbles: true }));
        select.dispatchEvent(new Event("change", { bubbles: true }));
    }
}
function openMenu(inst) {
    if (inst.select.disabled)
        return;
    if (openInstance === inst) {
        closeMenu(true);
        return;
    }
    closeMenu(false);
    const menu = document.createElement("div");
    menu.className = "glass-select-menu";
    menu.setAttribute("role", "listbox");
    const options = Array.from(inst.select.options);
    let selectedBtnIdx = -1;
    let enabledIdx = 0;
    for (const opt of options) {
        const btn = document.createElement("button");
        btn.type = "button";
        btn.className = "glass-select-option";
        btn.setAttribute("role", "option");
        btn.dataset.value = opt.value;
        btn.disabled = opt.disabled;
        const isSelected = opt.selected || opt.value === inst.select.value;
        if (isSelected) {
            btn.classList.add("is-selected");
            btn.setAttribute("aria-selected", "true");
            if (!opt.disabled)
                selectedBtnIdx = enabledIdx;
        }
        else {
            btn.setAttribute("aria-selected", "false");
        }
        if (!opt.disabled)
            enabledIdx++;
        const textSpan = document.createElement("span");
        textSpan.className = "glass-select-option-label";
        textSpan.textContent = opt.textContent?.trim() ?? "";
        btn.appendChild(textSpan);
        const checkWrap = document.createElement("span");
        checkWrap.className = "glass-select-check-wrap";
        if (isSelected) {
            checkWrap.innerHTML = CHECK_SVG;
        }
        btn.appendChild(checkWrap);
        btn.addEventListener("click", (ev) => {
            ev.preventDefault();
            ev.stopPropagation();
            if (!opt.disabled) {
                selectOptionValue(inst, opt.value);
            }
        });
        menu.appendChild(btn);
    }
    document.body.appendChild(menu);
    menuEl = menu;
    openInstance = inst;
    inst.trigger.classList.add("is-open");
    inst.trigger.setAttribute("aria-expanded", "true");
    positionMenu(inst.trigger, menu);
    if (selectedBtnIdx >= 0) {
        highlightOption(selectedBtnIdx);
    }
    else {
        highlightOption(0);
    }
    requestAnimationFrame(() => {
        if (menuEl === menu) {
            menu.classList.add("is-open");
        }
    });
}
function patchSelectProperties(select, inst) {
    if (nativeValueDesc && nativeValueDesc.get && nativeValueDesc.set) {
        Object.defineProperty(select, "value", {
            configurable: true,
            get() {
                return nativeValueDesc.get.call(this);
            },
            set(v) {
                nativeValueDesc.set.call(this, v);
                syncTrigger(inst);
            },
        });
    }
    if (nativeIndexDesc && nativeIndexDesc.get && nativeIndexDesc.set) {
        Object.defineProperty(select, "selectedIndex", {
            configurable: true,
            get() {
                return nativeIndexDesc.get.call(this);
            },
            set(v) {
                nativeIndexDesc.set.call(this, v);
                syncTrigger(inst);
            },
        });
    }
}
export function enhanceSelect(select) {
    if (select.getAttribute(ENHANCED_ATTR) === "1" || instances.has(select))
        return;
    if (select.multiple || select.size > 1)
        return;
    if (select.dataset.nativeSelect === "true")
        return;
    select.setAttribute(ENHANCED_ATTR, "1");
    select.classList.add("glass-select-native");
    select.tabIndex = -1;
    select.setAttribute("aria-hidden", "true");
    const trigger = document.createElement("button");
    trigger.type = "button";
    trigger.className = "glass-select-trigger";
    trigger.setAttribute("aria-haspopup", "listbox");
    trigger.setAttribute("aria-expanded", "false");
    // Mirror layout/variant classes from the original select
    const variantClasses = [
        "cloud-route-select",
        "doc-batch-select",
        "sort-select",
        "mt-project-select",
        "amt-select",
        "amt-format-select",
    ];
    for (const cls of variantClasses) {
        if (select.classList.contains(cls)) {
            trigger.classList.add(`glass-select--${cls}`);
        }
    }
    const labelEl = document.createElement("span");
    labelEl.className = "glass-select-label";
    trigger.appendChild(labelEl);
    const chevronWrap = document.createElement("span");
    chevronWrap.className = "glass-select-chevron-wrap";
    chevronWrap.innerHTML = CHEVRON_SVG;
    trigger.appendChild(chevronWrap);
    const onNativeChange = () => syncTrigger(inst);
    const observer = new MutationObserver(() => {
        syncTrigger(inst);
        if (openInstance === inst) {
            openMenu(inst);
        }
    });
    const inst = {
        select,
        trigger,
        labelEl,
        observer,
        onNativeChange,
    };
    instances.set(select, inst);
    activeSelects.add(select);
    patchSelectProperties(select, inst);
    select.addEventListener("change", onNativeChange);
    select.addEventListener("input", onNativeChange);
    observer.observe(select, {
        childList: true,
        subtree: true,
        attributes: true,
        attributeFilter: ["disabled", "hidden", "style", "title", "aria-label", "selected"],
    });
    trigger.addEventListener("click", (ev) => {
        ev.preventDefault();
        ev.stopPropagation();
        openMenu(inst);
    });
    trigger.addEventListener("keydown", (ev) => {
        if (ev.key === "ArrowDown" || ev.key === "ArrowUp") {
            ev.preventDefault();
            if (openInstance !== inst) {
                openMenu(inst);
            }
            else {
                highlightOption(activeOptionIndex + (ev.key === "ArrowDown" ? 1 : -1));
            }
        }
        else if (ev.key === "Enter" || ev.key === " ") {
            ev.preventDefault();
            if (openInstance !== inst) {
                openMenu(inst);
            }
            else if (menuEl) {
                const items = Array.from(menuEl.querySelectorAll(".glass-select-option:not(:disabled)"));
                const target = items[activeOptionIndex];
                if (target && target.dataset.value !== undefined) {
                    selectOptionValue(inst, target.dataset.value);
                }
            }
        }
        else if (ev.key === "Escape" && openInstance === inst) {
            ev.preventDefault();
            closeMenu(true);
        }
        else if (ev.key === "Home" && openInstance === inst) {
            ev.preventDefault();
            highlightOption(0);
        }
        else if (ev.key === "End" && openInstance === inst && menuEl) {
            ev.preventDefault();
            const items = menuEl.querySelectorAll(".glass-select-option:not(:disabled)");
            highlightOption(items.length - 1);
        }
    });
    select.insertAdjacentElement("afterend", trigger);
    syncTrigger(inst);
}
function cleanupDetachedSelects() {
    for (const select of Array.from(activeSelects)) {
        if (!select.isConnected) {
            const inst = instances.get(select);
            if (inst) {
                if (openInstance === inst)
                    closeMenu(false);
                inst.observer.disconnect();
                select.removeEventListener("change", inst.onNativeChange);
                select.removeEventListener("input", inst.onNativeChange);
                if (inst.trigger.parentNode) {
                    inst.trigger.parentNode.removeChild(inst.trigger);
                }
                instances.delete(select);
            }
            activeSelects.delete(select);
        }
    }
}
export function enhanceAllSelects(root = document) {
    const selects = root.querySelectorAll("select");
    selects.forEach((s) => enhanceSelect(s));
}
export function initGlassSelect() {
    if (initialized)
        return;
    initialized = true;
    enhanceAllSelects(document);
    const bodyObserver = new MutationObserver((mutations) => {
        let hasRemovals = false;
        for (const m of mutations) {
            if (m.removedNodes.length > 0)
                hasRemovals = true;
            for (const node of Array.from(m.addedNodes)) {
                if (!(node instanceof HTMLElement))
                    continue;
                if (node.tagName === "SELECT") {
                    enhanceSelect(node);
                }
                else if (node.querySelectorAll) {
                    const nested = node.querySelectorAll("select");
                    if (nested.length > 0) {
                        nested.forEach((s) => enhanceSelect(s));
                    }
                }
            }
        }
        if (hasRemovals) {
            cleanupDetachedSelects();
        }
    });
    bodyObserver.observe(document.body, { childList: true, subtree: true });
    document.addEventListener("pointerdown", (ev) => {
        if (!openInstance || !menuEl)
            return;
        const target = ev.target;
        if (!target)
            return;
        if (menuEl.contains(target) || openInstance.trigger.contains(target))
            return;
        closeMenu(false);
    }, true);
    document.addEventListener("keydown", (ev) => {
        if (!openInstance)
            return;
        if (ev.key === "Escape") {
            ev.preventDefault();
            closeMenu(true);
        }
    }, true);
    window.addEventListener("resize", () => {
        if (openInstance)
            closeMenu(false);
    });
    window.addEventListener("scroll", (ev) => {
        if (!openInstance || !menuEl)
            return;
        if (ev.target instanceof Node && menuEl.contains(ev.target))
            return;
        closeMenu(false);
    }, true);
}
