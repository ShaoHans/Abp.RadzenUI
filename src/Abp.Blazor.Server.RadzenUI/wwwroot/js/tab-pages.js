window.abpRadzenTabPages = window.abpRadzenTabPages || {
    clear: function (prefix) {
        if (!prefix) {
            return;
        }

        Object.keys(window.sessionStorage)
            .filter(key => key.startsWith(prefix))
            .forEach(key => window.sessionStorage.removeItem(key));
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
