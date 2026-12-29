(() => {
if (window.__billiardsSiteInitialized) return;
window.__billiardsSiteInitialized = true;

document.addEventListener('alpine:init', () => {
    Alpine.data('toastManager', () => ({
        toasts: [],
        addToast(message, type = 'success', persist = false, actionLabel = '', actionUrl = '') {
            const id = Date.now() + Math.random();
            this.toasts.push({ id, message, type, actionLabel, actionUrl });
            if (!persist) {
                const timeout = type === 'success' ? 4500 : 10000;
                setTimeout(() => this.removeToast(id), timeout);
            }
        },
        removeToast(id) {
            this.toasts = this.toasts.filter(toast => toast.id !== id);
        }
    }));

    Alpine.data('confirmDialog', () => ({
        open: false,
        message: '',
        element: null,
        isDanger: false,
        init() {
            window.appConfirm = (element, message, danger) => {
                this.message = message;
                this.element = element;
                this.isDanger = danger === true || danger === 'true';
                this.open = true;
                this.$nextTick(() => setTimeout(() => this.$refs.cancelBtn?.focus(), 100));
            };
        },
        confirm() {
            this.open = false;
            if (this.element?.type === 'submit' && this.element.form) {
                if (this.element.name) {
                    const input = document.createElement('input');
                    input.type = 'hidden';
                    input.name = this.element.name;
                    input.value = this.element.value;
                    this.element.form.appendChild(input);
                }
                this.element.form.requestSubmit();
            } else if (this.element?.href) {
                window.location.href = this.element.href;
            }
        },
        cancel() {
            this.open = false;
            if (!this.element) return;

            const previousElement = this.element;
            this.element = null;
            setTimeout(() => {
                if (document.body.contains(previousElement)) previousElement.focus();
                else document.body.focus();
            }, 100);
        },
        trapFocus(event) {
            if (!this.open) return;
            const focusable = this.$el.querySelectorAll('button, [href], input, select, textarea, [tabindex]:not([tabindex="-1"])');
            if (focusable.length === 0) return;

            const first = focusable[0];
            const last = focusable[focusable.length - 1];
            if (event.shiftKey && document.activeElement === first) {
                last.focus();
                event.preventDefault();
            } else if (!event.shiftKey && document.activeElement === last) {
                first.focus();
                event.preventDefault();
            }
        }
    }));

    Alpine.data('advanceBracketModal', () => ({
        open: false,
        handleOpenModal(event) {
            if (event.detail === 'advanceModal') {
                this.open = true;
            }
        },
        close() {
            this.open = false;
        }
    }));
});

const activeTabClasses = [
    'border-[var(--color-primary)]',
    'text-[var(--color-primary)]',
    'dark:text-white'
];

const inactiveTabClasses = [
    'border-transparent',
    'text-gray-500',
    'hover:text-gray-700',
    'dark:hover:text-gray-300'
];

function closeAdminDropdown(dropdown) {
    const button = dropdown.querySelector('[data-admin-dropdown-toggle]');
    const menu = dropdown.querySelector('[data-admin-dropdown-menu]');
    const chevron = dropdown.querySelector('[data-admin-dropdown-chevron]');

    menu?.classList.add('hidden');
    chevron?.classList.remove('rotate-180');
    button?.setAttribute('aria-expanded', 'false');
}

function setTournamentTab(container, requestedTab, updateHash = false) {
    const tabs = Array.from(container.querySelectorAll('[data-tournament-tab]'));
    const panels = Array.from(container.querySelectorAll('[data-tournament-panel]'));
    const availableTabs = tabs.map(tab => tab.dataset.tournamentTab);
    const activeTab = availableTabs.includes(requestedTab) ? requestedTab : 'overview';

    tabs.forEach(tab => {
        const isActive = tab.dataset.tournamentTab === activeTab;
        tab.setAttribute('aria-selected', String(isActive));
        tab.setAttribute('tabindex', isActive ? '0' : '-1');
        activeTabClasses.forEach(className => tab.classList.toggle(className, isActive));
        inactiveTabClasses.forEach(className => tab.classList.toggle(className, !isActive));
    });

    panels.forEach(panel => {
        panel.classList.toggle('hidden', panel.dataset.tournamentPanel !== activeTab);
    });

    if (updateHash && window.location.hash !== `#${activeTab}`) {
        window.history.replaceState(null, '', `#${activeTab}`);
    }
}

function initializeTournamentTabs(root = document) {
    const containers = root.matches?.('[data-tournament-tabs]')
        ? [root]
        : root.querySelectorAll('[data-tournament-tabs]');

    containers.forEach(container => {
        setTournamentTab(container, window.location.hash.substring(1) || 'overview');
    });
}

function closeAthleteEditModal(modal) {
    if (!modal || modal.classList.contains('hidden')) return;

    modal.classList.add('hidden');
    modal.setAttribute('aria-hidden', 'true');
    document.body.classList.remove('overflow-hidden');

    const returnFocus = modal._returnFocus;
    modal._returnFocus = null;
    if (returnFocus instanceof HTMLElement && document.body.contains(returnFocus)) {
        returnFocus.focus();
    }
}

function updateAthletePagination(list) {
    const rows = Array.from(list.querySelectorAll('[data-athlete-row]'));
    const pagination = list.querySelector('[data-athlete-pagination]');
    if (!pagination) return;

    const pageSize = Number(list.dataset.pageSize) || 20;
    const totalPages = Math.max(1, Math.ceil(rows.length / pageSize));
    const requestedPage = Number(list.dataset.currentPage) || 1;
    const currentPage = Math.min(Math.max(requestedPage, 1), totalPages);
    const firstRow = (currentPage - 1) * pageSize;
    const lastRow = firstRow + pageSize;

    list.dataset.currentPage = String(currentPage);
    rows.forEach((row, index) => row.classList.toggle('hidden', index < firstRow || index >= lastRow));

    const previous = pagination.querySelector('[data-athlete-page-previous]');
    const next = pagination.querySelector('[data-athlete-page-next]');
    const status = pagination.querySelector('[data-athlete-page-status]');
    if (previous) previous.disabled = currentPage === 1;
    if (next) next.disabled = currentPage === totalPages;
    if (status) status.textContent = `Trang ${currentPage} / ${totalPages}`;
}

function initializeAthleteManagement(root = document) {
    const managementAreas = root.matches?.('[data-athlete-management]')
        ? [root]
        : root.querySelectorAll('[data-athlete-management]');

    managementAreas.forEach(management => {
        management.querySelectorAll('[data-athlete-list]').forEach(list => updateAthletePagination(list));
        management.querySelectorAll('[data-athlete-search-form]').forEach(form => {
            const input = form.querySelector('[data-athlete-search-input]');
            const clear = form.querySelector('[data-athlete-search-clear]');
            const hasValue = input?.value.trim().length > 0;
            clear?.classList.toggle('hidden', !hasValue);
            clear?.classList.toggle('flex', hasValue);
        });
    });
}

document.addEventListener('DOMContentLoaded', () => {
    initializeTournamentTabs();
    initializeAthleteManagement();
});

document.body.addEventListener('htmx:afterSwap', event => {
    initializeTournamentTabs(event.detail.target);
    initializeAthleteManagement(event.detail.target);
});

window.addEventListener('hashchange', () => {
    document.querySelectorAll('[data-tournament-tabs]').forEach(container => {
        setTournamentTab(container, window.location.hash.substring(1) || 'overview');
    });
});

document.addEventListener('keydown', event => {
    if (event.key === 'Escape') {
        document.querySelectorAll('[data-admin-dropdown]').forEach(closeAdminDropdown);
        document.querySelectorAll('[data-edit-athlete-modal]').forEach(closeAthleteEditModal);
        return;
    }

    if (event.key === 'Tab') {
        const modal = document.querySelector('[data-edit-athlete-modal]:not(.hidden)');
        if (!modal) return;

        const focusable = Array.from(modal.querySelectorAll('button:not([disabled]), [href], input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])'));
        if (focusable.length === 0) return;

        const first = focusable[0];
        const last = focusable[focusable.length - 1];
        if (event.shiftKey && document.activeElement === first) {
            last.focus();
            event.preventDefault();
        } else if (!event.shiftKey && document.activeElement === last) {
            first.focus();
            event.preventDefault();
        }
    }
});

document.addEventListener('input', event => {
    if (!(event.target instanceof Element) || !event.target.matches('[data-athlete-search-input]')) return;

    const form = event.target.closest('[data-athlete-search-form]');
    const clear = form?.querySelector('[data-athlete-search-clear]');
    const hasValue = event.target.value.trim().length > 0;
    clear?.classList.toggle('hidden', !hasValue);
    clear?.classList.toggle('flex', hasValue);
});

document.addEventListener('click', event => {
    if (!(event.target instanceof Element)) return;

    const adminToggle = event.target.closest('[data-admin-dropdown-toggle]');
    if (adminToggle) {
        const dropdown = adminToggle.closest('[data-admin-dropdown]');
        const menu = dropdown?.querySelector('[data-admin-dropdown-menu]');
        const chevron = dropdown?.querySelector('[data-admin-dropdown-chevron]');
        const willOpen = menu?.classList.contains('hidden') === true;

        document.querySelectorAll('[data-admin-dropdown]').forEach(candidate => {
            if (candidate !== dropdown) closeAdminDropdown(candidate);
        });

        menu?.classList.toggle('hidden', !willOpen);
        chevron?.classList.toggle('rotate-180', willOpen);
        adminToggle.setAttribute('aria-expanded', String(willOpen));
    } else {
        document.querySelectorAll('[data-admin-dropdown]').forEach(dropdown => {
            if (!dropdown.contains(event.target)) closeAdminDropdown(dropdown);
        });
    }

    const mobileToggle = event.target.closest('[data-mobile-menu-toggle]');
    if (mobileToggle) {
        const navigation = mobileToggle.closest('[data-navigation-root]');
        const menu = navigation?.querySelector('[data-mobile-menu]');
        const openIcon = navigation?.querySelector('[data-mobile-menu-open-icon]');
        const closeIcon = navigation?.querySelector('[data-mobile-menu-close-icon]');
        const willOpen = menu?.classList.contains('hidden') === true;

        menu?.classList.toggle('hidden', !willOpen);
        openIcon?.classList.toggle('hidden', willOpen);
        closeIcon?.classList.toggle('hidden', !willOpen);
        mobileToggle.setAttribute('aria-expanded', String(willOpen));
        mobileToggle.setAttribute('aria-label', willOpen ? 'Đóng menu' : 'Mở menu');
    }

    const tournamentTab = event.target.closest('[data-tournament-tab]');
    if (tournamentTab) {
        const container = tournamentTab.closest('[data-tournament-tabs]');
        if (container) setTournamentTab(container, tournamentTab.dataset.tournamentTab, true);
    }

    const editAthlete = event.target.closest('[data-edit-athlete]');
    if (editAthlete) {
        const management = editAthlete.closest('[data-athlete-management]');
        const modal = management?.querySelector('[data-edit-athlete-modal]');
        const idInput = modal?.querySelector('input[data-edit-athlete-id]');
        const nameInput = modal?.querySelector('input[data-edit-athlete-name]');
        if (modal && idInput && nameInput) {
            idInput.value = editAthlete.dataset.athleteId || '';
            nameInput.value = editAthlete.dataset.athleteName || '';
            modal._returnFocus = editAthlete;
            modal.classList.remove('hidden');
            modal.setAttribute('aria-hidden', 'false');
            document.body.classList.add('overflow-hidden');
            setTimeout(() => {
                nameInput.focus();
                nameInput.select();
            }, 50);
        }
        return;
    }

    const cancelAthleteEdit = event.target.closest('[data-edit-athlete-cancel]');
    if (cancelAthleteEdit) {
        closeAthleteEditModal(cancelAthleteEdit.closest('[data-edit-athlete-modal]'));
        return;
    }

    const clearAthleteSearch = event.target.closest('[data-athlete-search-clear]');
    if (clearAthleteSearch) {
        const form = clearAthleteSearch.closest('[data-athlete-search-form]');
        const input = form?.querySelector('[data-athlete-search-input]');
        if (form && input) {
            input.value = '';
            form.requestSubmit();
        }
        return;
    }

    const previousAthletePage = event.target.closest('[data-athlete-page-previous]');
    const nextAthletePage = event.target.closest('[data-athlete-page-next]');
    if (previousAthletePage || nextAthletePage) {
        const list = event.target.closest('[data-athlete-list]');
        if (list) {
            const currentPage = Number(list.dataset.currentPage) || 1;
            list.dataset.currentPage = String(currentPage + (nextAthletePage ? 1 : -1));
            updateAthletePagination(list);
            list.scrollIntoView({ behavior: 'smooth', block: 'start' });
        }
        return;
    }

    const stopPropagation = event.target.closest('[data-stop-propagation]');
    if (stopPropagation) event.stopPropagation();

    const confirmation = event.target.closest('[data-confirm-message]');
    if (confirmation) {
        event.preventDefault();
        window.appConfirm(
            confirmation,
            confirmation.dataset.confirmMessage,
            confirmation.dataset.confirmDanger === 'true');
        return;
    }

    const historyBack = event.target.closest('[data-history-back]');
    if (historyBack) {
        event.preventDefault();
        if (window.history.length > 1) window.history.back();
        else window.location.href = historyBack.href;
        return;
    }

    const navigation = event.target.closest('[data-navigate-url]');
    if (navigation && !event.target.closest('a, button, input, select, textarea, label')) {
        window.location.href = navigation.dataset.navigateUrl;
        return;
    }

    const matchAction = event.target.closest('[data-match-action]');
    if (matchAction) {
        const action = matchAction.dataset.matchAction;
        if (action === 'table-name') window.updateTableName();
        if (action === 'record-rack') window.recordRack(Number(matchAction.dataset.entrantId));
        if (action === 'stats') {
            const values = matchAction.dataset.stats.split(',').map(Number);
            window.updateStats(...values);
        }
        if (action === 'reopen') window.reopenMatch();
        if (action === 'undo-rack') window.undoLastRack();
        return;
    }

    if (event.target.closest('[data-toggle-fullscreen]')) {
        window.toggleFullscreen();
    }
});
})();
