window.abpRadzenTabPages = window.abpRadzenTabPages || {
    clear: function (prefix) {
        if (!prefix) {
            return;
        }

        Object.keys(window.sessionStorage)
            .filter(key => key.startsWith(prefix))
            .forEach(key => window.sessionStorage.removeItem(key));
    },

    attach: function (list) {
        // The scrollbar is hidden, so a plain wheel has to scroll the row.
        list.addEventListener("wheel", event => {
            if (event.ctrlKey || event.shiftKey || !event.deltaY || Math.abs(event.deltaX) > Math.abs(event.deltaY)
                || list.scrollWidth <= list.clientWidth) {
                return;
            }

            event.preventDefault();
            // Firefox reports lines instead of pixels.
            const delta = event.deltaY * (event.deltaMode === 1 ? 32 : 1);
            list.scrollLeft += window.getComputedStyle(list).direction === "rtl" ? -delta : delta;
        }, { passive: false });

        // Middle click closes the tab instead of opening its link in a new browser tab.
        const closeButton = event => event.button === 1 ? event.target.closest(".app-tab")?.querySelector(".app-tab__close") : null;
        list.addEventListener("mousedown", event => {
            if (closeButton(event)) {
                event.preventDefault();
            }
        });
        list.addEventListener("auxclick", event => {
            const button = closeButton(event);
            if (button) {
                event.preventDefault();
                button.click();
            }
        });
    },

    // Not element.scrollIntoView(): that also scrolls the page.
    scrollIntoView: function (element) {
        let bar = element ? element.parentElement : null;
        while (bar && !["auto", "scroll"].includes(window.getComputedStyle(bar).overflowX)) {
            bar = bar.parentElement;
        }

        if (!bar) {
            return;
        }

        // The row gets narrower later too, e.g. when the page's scrollbar appears once its data is there.
        bar.abpActiveTab = element;
        if (!bar.abpResizeObserver) {
            bar.abpResizeObserver = new ResizeObserver(() => this.reveal(bar, bar.abpActiveTab));
            bar.abpResizeObserver.observe(bar);
        }

        this.reveal(bar, element);
    },

    reveal: function (bar, element) {
        if (!element.isConnected) {
            return;
        }

        const barRect = bar.getBoundingClientRect();
        const rect = element.getBoundingClientRect();
        if (rect.left < barRect.left) {
            bar.scrollLeft += rect.left - barRect.left;
        } else if (rect.right > barRect.right) {
            bar.scrollLeft += rect.right - barRect.right;
        }
    }
};
