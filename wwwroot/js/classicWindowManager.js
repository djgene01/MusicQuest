(() => {
    const SNAP_THRESHOLD = 14;
    const STACKED_BREAKPOINT = 1100;
    const MIN_VISIBLE_WIDTH = 140;
    const MIN_VISIBLE_HEIGHT = 28;
    const WINDOW_SELECTOR = ".classic-desktop-window";
    const DRAG_SELECTOR = ".classic-window-drag-handle";
    const RESIZE_SELECTOR = ".classic-resize-handle";
    let desktopManager = null;

    function isStackedMode() {
        return window.innerWidth <= STACKED_BREAKPOINT;
    }

    function destroyDesktopManager() {
        if (!desktopManager) {
            return;
        }

        window.removeEventListener("resize", desktopManager.onViewportResize);
        window.removeEventListener("pointermove", desktopManager.onPointerMove);
        window.removeEventListener("pointerup", desktopManager.onPointerUp);
        window.removeEventListener("pointercancel", desktopManager.onPointerUp);

        for (const win of desktopManager.windows.values()) {
            win.element.removeEventListener("pointerdown", win.onFocus);
            win.dragHandle?.removeEventListener("pointerdown", win.onDragStart);
            for (const handle of win.resizeHandles) {
                handle.removeEventListener("pointerdown", handle.__mqResizeStart);
            }
        }

        desktopManager = null;
    }

    function cloneRect(rect) {
        return {
            left: rect.left,
            top: rect.top,
            width: rect.width,
            height: rect.height,
            zIndex: rect.zIndex
        };
    }

    function getDesktopBounds(container) {
        const shell = container.closest(".classic-app");
        const shellStyle = shell ? window.getComputedStyle(shell) : null;
        const paddingLeft = shellStyle ? parseFloat(shellStyle.paddingLeft) || 0 : 0;
        const paddingRight = shellStyle ? parseFloat(shellStyle.paddingRight) || 0 : 0;
        const paddingTop = shellStyle ? parseFloat(shellStyle.paddingTop) || 0 : 0;
        const paddingBottom = shellStyle ? parseFloat(shellStyle.paddingBottom) || 0 : 0;

        return {
            width: Math.max(window.innerWidth - paddingLeft - paddingRight, 320),
            height: Math.max(window.innerHeight - paddingTop - paddingBottom, 320)
        };
    }

    function getVisibleClamp(rect, bounds) {
        return {
            minLeft: Math.min(0, MIN_VISIBLE_WIDTH - rect.width),
            maxLeft: Math.max(0, bounds.width - MIN_VISIBLE_WIDTH),
            minTop: 0,
            maxTop: Math.max(0, bounds.height - MIN_VISIBLE_HEIGHT)
        };
    }

    function clampWindow(win, bounds) {
        const rect = win.rect;
        rect.width = Math.max(win.minWidth, Math.min(rect.width, bounds.width));
        rect.height = Math.max(win.minHeight, Math.min(rect.height, bounds.height));
        const limits = getVisibleClamp(rect, bounds);
        rect.left = Math.max(limits.minLeft, Math.min(rect.left, limits.maxLeft));
        rect.top = Math.max(limits.minTop, Math.min(rect.top, limits.maxTop));
    }

    function applyWindowRect(win) {
        const { element, rect } = win;
        element.style.left = `${rect.left}px`;
        element.style.top = `${rect.top}px`;
        element.style.width = `${rect.width}px`;
        element.style.height = `${rect.height}px`;
        element.style.zIndex = String(rect.zIndex);
    }

    function normalizeZOrder() {
        if (!desktopManager) {
            return;
        }

        const ordered = Array.from(desktopManager.windows.values())
            .sort((a, b) => a.rect.zIndex - b.rect.zIndex);

        ordered.forEach((win, index) => {
            win.rect.zIndex = 10 + index;
            win.element.style.zIndex = String(win.rect.zIndex);
        });
    }

    function focusWindow(windowId) {
        if (!desktopManager || isStackedMode()) {
            return;
        }

        const win = desktopManager.windows.get(windowId);
        if (!win) {
            return;
        }

        const highestZ = Math.max(...Array.from(desktopManager.windows.values()).map(item => item.rect.zIndex));
        if (win.rect.zIndex < highestZ) {
            win.rect.zIndex = highestZ + 1;
            normalizeZOrder();
            schedulePersist();
        }
    }

    function schedulePersist() {
        if (!desktopManager || !desktopManager.dotNetRef || isStackedMode()) {
            return;
        }

        clearTimeout(desktopManager.persistTimer);
        desktopManager.persistTimer = window.setTimeout(() => {
            const layout = Array.from(desktopManager.windows.values())
                .map(win => ({
                    windowId: win.id,
                    left: Math.round(win.rect.left),
                    top: Math.round(win.rect.top),
                    width: Math.round(win.rect.width),
                    height: Math.round(win.rect.height),
                    zIndex: win.rect.zIndex
                }))
                .sort((a, b) => a.zIndex - b.zIndex);

            desktopManager.dotNetRef.invokeMethodAsync("UpdateClassicDesktopLayout", layout)
                .catch(() => { });
        }, 120);
    }

    function getSnapTargets(activeId) {
        const bounds = getDesktopBounds(desktopManager.container);
        const horizontal = [0, bounds.width];
        const vertical = [0, bounds.height];

        for (const win of desktopManager.windows.values()) {
            if (win.id === activeId) {
                continue;
            }

            horizontal.push(win.rect.left, win.rect.left + win.rect.width);
            vertical.push(win.rect.top, win.rect.top + win.rect.height);
        }

        return { horizontal, vertical, bounds };
    }

    function snapValue(value, targets) {
        for (const target of targets) {
            if (Math.abs(value - target) <= SNAP_THRESHOLD) {
                return target;
            }
        }

        return null;
    }

    function snapDragRect(win, left, top) {
        const { horizontal, vertical, bounds } = getSnapTargets(win.id);
        const right = left + win.rect.width;
        const bottom = top + win.rect.height;
        const snappedLeft = snapValue(left, horizontal);
        const snappedRight = snapValue(right, horizontal);
        const snappedTop = snapValue(top, vertical);
        const snappedBottom = snapValue(bottom, vertical);

        if (snappedLeft !== null) {
            left = snappedLeft;
        } else if (snappedRight !== null) {
            left = snappedRight - win.rect.width;
        }

        if (snappedTop !== null) {
            top = snappedTop;
        } else if (snappedBottom !== null) {
            top = snappedBottom - win.rect.height;
        }

        const limits = getVisibleClamp(win.rect, bounds);
        return {
            left: Math.max(limits.minLeft, Math.min(left, limits.maxLeft)),
            top: Math.max(limits.minTop, Math.min(top, limits.maxTop))
        };
    }

    function snapResizeRect(win, rect, direction) {
        const { horizontal, vertical, bounds } = getSnapTargets(win.id);
        let left = rect.left;
        let top = rect.top;
        let right = rect.left + rect.width;
        let bottom = rect.top + rect.height;

        if (direction.includes("w")) {
            const snappedLeft = snapValue(left, horizontal);
            if (snappedLeft !== null) {
                left = snappedLeft;
            }
        }

        if (direction.includes("e")) {
            const snappedRight = snapValue(right, horizontal);
            if (snappedRight !== null) {
                right = snappedRight;
            }
        }

        if (direction.includes("n")) {
            const snappedTop = snapValue(top, vertical);
            if (snappedTop !== null) {
                top = snappedTop;
            }
        }

        if (direction.includes("s")) {
            const snappedBottom = snapValue(bottom, vertical);
            if (snappedBottom !== null) {
                bottom = snappedBottom;
            }
        }

        right = Math.min(right, bounds.width);
        bottom = Math.min(bottom, bounds.height);
        left = Math.max(0, left);
        top = Math.max(0, top);

        rect.left = left;
        rect.top = top;
        rect.width = right - left;
        rect.height = bottom - top;
    }

    function shouldSkipDragStart(event) {
        return Boolean(event.target?.closest("button, input, select, textarea, a, label, [data-no-drag]"));
    }

    function beginInteraction(event, win, mode, direction) {
        if (!desktopManager || event.button !== 0 || isStackedMode()) {
            return;
        }

        if (mode === "drag" && shouldSkipDragStart(event)) {
            return;
        }

        event.preventDefault();
        focusWindow(win.id);

        desktopManager.activeInteraction = {
            id: win.id,
            mode,
            direction,
            pointerId: event.pointerId,
            startX: event.clientX,
            startY: event.clientY,
            startRect: cloneRect(win.rect)
        };

        win.element.classList.add("is-moving");
        win.element.setPointerCapture?.(event.pointerId);
    }

    function handlePointerMove(event) {
        if (!desktopManager || !desktopManager.activeInteraction) {
            return;
        }

        const interaction = desktopManager.activeInteraction;
        const win = desktopManager.windows.get(interaction.id);
        if (!win) {
            return;
        }

        const dx = event.clientX - interaction.startX;
        const dy = event.clientY - interaction.startY;

        if (interaction.mode === "drag") {
            const snapped = snapDragRect(win, interaction.startRect.left + dx, interaction.startRect.top + dy);
            win.rect.left = snapped.left;
            win.rect.top = snapped.top;
        } else {
            const bounds = getDesktopBounds(desktopManager.container);
            const direction = interaction.direction;
            const rect = cloneRect(interaction.startRect);

            if (direction.includes("e")) {
                rect.width = interaction.startRect.width + dx;
            }

            if (direction.includes("s")) {
                rect.height = interaction.startRect.height + dy;
            }

            if (direction.includes("w")) {
                rect.left = interaction.startRect.left + dx;
                rect.width = interaction.startRect.width - dx;
            }

            if (direction.includes("n")) {
                rect.top = interaction.startRect.top + dy;
                rect.height = interaction.startRect.height - dy;
            }

            if (rect.width < win.minWidth) {
                if (direction.includes("w")) {
                    rect.left -= win.minWidth - rect.width;
                }

                rect.width = win.minWidth;
            }

            if (rect.height < win.minHeight) {
                if (direction.includes("n")) {
                    rect.top -= win.minHeight - rect.height;
                }

                rect.height = win.minHeight;
            }

            snapResizeRect(win, rect, direction);

            rect.width = Math.max(win.minWidth, Math.min(rect.width, bounds.width));
            rect.height = Math.max(win.minHeight, Math.min(rect.height, bounds.height));
            const limits = getVisibleClamp(rect, bounds);
            rect.left = Math.max(limits.minLeft, Math.min(rect.left, limits.maxLeft));
            rect.top = Math.max(limits.minTop, Math.min(rect.top, limits.maxTop));

            if (rect.left + rect.width > bounds.width) {
                rect.width = bounds.width - rect.left;
            }

            if (rect.top + rect.height > bounds.height) {
                rect.height = bounds.height - rect.top;
            }

            win.rect.left = rect.left;
            win.rect.top = rect.top;
            win.rect.width = Math.max(win.minWidth, rect.width);
            win.rect.height = Math.max(win.minHeight, rect.height);
        }

        applyWindowRect(win);
    }

    function handlePointerUp() {
        if (!desktopManager || !desktopManager.activeInteraction) {
            return;
        }

        const interaction = desktopManager.activeInteraction;
        const win = desktopManager.windows.get(interaction.id);
        if (win) {
            win.element.classList.remove("is-moving");
        }

        desktopManager.activeInteraction = null;
        schedulePersist();
    }

    function applySavedLayout(windows) {
        const layoutMap = new Map((windows || []).map(win => [win.windowId, win]));
        const bounds = getDesktopBounds(desktopManager.container);

        for (const win of desktopManager.windows.values()) {
            const saved = layoutMap.get(win.id);
            if (saved) {
                win.rect.left = Number(saved.left) || 0;
                win.rect.top = Number(saved.top) || 0;
                win.rect.width = Number(saved.width) || win.minWidth;
                win.rect.height = Number(saved.height) || win.minHeight;
                win.rect.zIndex = Number(saved.zIndex) || win.rect.zIndex;
            }

            clampWindow(win, bounds);
        }

        normalizeZOrder();

        for (const win of desktopManager.windows.values()) {
            applyWindowRect(win);
        }
    }

    function syncResponsiveMode() {
        if (!desktopManager) {
            return;
        }

        const stacked = isStackedMode();
        desktopManager.container.classList.toggle("is-stacked", stacked);

        for (const win of desktopManager.windows.values()) {
            if (stacked) {
                win.element.style.left = "";
                win.element.style.top = "";
                win.element.style.width = "";
                win.element.style.height = "";
                win.element.style.zIndex = "";
            }
        }

        if (!stacked) {
            applySavedLayout(Array.from(desktopManager.windows.values()).map(win => ({
                windowId: win.id,
                left: win.rect.left,
                top: win.rect.top,
                width: win.rect.width,
                height: win.rect.height,
                zIndex: win.rect.zIndex
            })));
        }
    }

    function fitWindowToContent(windowId) {
        if (!desktopManager || isStackedMode()) {
            return;
        }

        const win = desktopManager.windows.get(windowId);
        if (!win) {
            return;
        }

        const titlebar = win.element.querySelector(".classic-titlebar");
        const body = win.element.querySelector(".classic-window-body");
        if (!body) {
            return;
        }

        const bounds = getDesktopBounds(desktopManager.container);
        const titleHeight = titlebar ? titlebar.offsetHeight : 0;
        const desiredHeight = Math.ceil(titleHeight + body.scrollHeight + 8);
        win.rect.height = Math.max(win.minHeight, Math.min(desiredHeight, bounds.height));
        clampWindow(win, bounds);
        applyWindowRect(win);
        schedulePersist();
    }

    function createWindowRecord(element) {
        const id = element.dataset.windowId;
        const dragHandle = element.querySelector(DRAG_SELECTOR);
        const resizeHandles = Array.from(element.querySelectorAll(RESIZE_SELECTOR));
        const win = {
            id,
            element,
            dragHandle,
            resizeHandles,
            minWidth: Number(element.dataset.minWidth) || 320,
            minHeight: Number(element.dataset.minHeight) || 220,
            rect: {
                left: 0,
                top: 0,
                width: Number(element.dataset.minWidth) || 320,
                height: Number(element.dataset.minHeight) || 220,
                zIndex: 10
            },
            onFocus: () => focusWindow(id),
            onDragStart: event => beginInteraction(event, win, "drag", ""),
        };

        element.addEventListener("pointerdown", win.onFocus);
        dragHandle?.addEventListener("pointerdown", win.onDragStart);

        for (const handle of resizeHandles) {
            const direction = handle.dataset.resize || "se";
            const listener = event => beginInteraction(event, win, "resize", direction);
            handle.__mqResizeStart = listener;
            handle.addEventListener("pointerdown", listener);
        }

        return win;
    }

    window.disposeClassicDesktop = destroyDesktopManager;
    window.fitClassicDesktopWindow = fitWindowToContent;

    window.initializeClassicDesktop = function initializeClassicDesktop(container, dotNetRef, windows) {
        destroyDesktopManager();
        if (!container) {
            return;
        }

        const manager = {
            container,
            dotNetRef,
            windows: new Map(),
            activeInteraction: null,
            persistTimer: 0,
            onPointerMove: handlePointerMove,
            onPointerUp: handlePointerUp,
            onViewportResize: () => {
                syncResponsiveMode();
                if (!isStackedMode()) {
                    schedulePersist();
                }
            }
        };

        desktopManager = manager;

        for (const element of container.querySelectorAll(WINDOW_SELECTOR)) {
            const win = createWindowRecord(element);
            manager.windows.set(win.id, win);
        }

        applySavedLayout(windows || []);
        syncResponsiveMode();

        window.addEventListener("resize", manager.onViewportResize);
        window.addEventListener("pointermove", manager.onPointerMove);
        window.addEventListener("pointerup", manager.onPointerUp);
        window.addEventListener("pointercancel", manager.onPointerUp);
    };
})();
