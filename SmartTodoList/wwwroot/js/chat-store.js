/* ===================================================
   SMART TODO LIST - ChatStore Module (ES Module)
   =================================================== */

class ChatStoreClass {
    constructor() {
        this.CURRENT_VERSION = 1;
        this.MAX_HISTORY_MESSAGES = 100;
        this.MAX_HISTORY_DAYS = 30;
        this.userId = null;
        this.historyKey = null;
        this.stateKey = null;
        this.syncChannel = null;
        this.syncCallback = null;
    }

    /**
     * Initialize the ChatStore scoped by user.
     * @param {string} userId - Logged in User ID
     */
    init(userId) {
        if (!userId) {
            console.error("[ChatStore] Initialize called without user ID.");
            return;
        }

        this.userId = userId;
        this.historyKey = `smarttodo.chat.history.${this.userId}`;
        this.stateKey = `smarttodo.chat.state.${this.userId}`;

        // Close any existing channel first
        if (this.syncChannel) {
            try {
                this.syncChannel.close();
            } catch (e) {
                // ignore
            }
        }

        // Initialize modern cross-tab sync channel
        if (typeof BroadcastChannel !== 'undefined') {
            this.syncChannel = new BroadcastChannel(`smarttodo.chat.sync.${this.userId}`);
            this.syncChannel.onmessage = (event) => {
                if (event.data && this.syncCallback) {
                    this.syncCallback(event.data);
                }
            };
        } else {
            // Fallback to legacy window storage listener
            window.addEventListener('storage', (event) => {
                if ((event.key === this.historyKey || event.key === this.stateKey) && this.syncCallback) {
                    this.syncCallback({
                        type: event.key === this.historyKey ? 'history' : 'state',
                        value: event.newValue
                    });
                }
            });
        }

        // Perform schema migration and age trimming immediately
        this._validateAndMigrate();
        this._trimOldMessages();
    }

    /**
     * Register a callback to fire when storage synchronizes from another tab.
     * @param {function} callback
     */
    onSync(callback) {
        this.syncCallback = callback;
    }

    /**
     * Get chat messages safely.
     * @returns {Array} List of stored messages
     */
    getMessages() {
        if (!this.historyKey) return [];
        try {
            const raw = localStorage.getItem(this.historyKey);
            if (!raw) return [];

            const parsed = JSON.parse(raw);
            if (parsed && parsed.version === this.CURRENT_VERSION && Array.isArray(parsed.messages)) {
                return parsed.messages;
            }
        } catch (e) {
            console.error("[ChatStore] Failed to parse local storage chat history, resetting:", e);
            this.clearCorruptedHistory();
        }
        return [];
    }

    /**
     * Save a message safely and sync across tabs.
     * @param {string} sender - 'user' or 'bot'
     * @param {string} text - The raw text content
     * @param {object|null} trace - Dev trace information
     */
    saveMessage(sender, text, trace = null) {
        if (!this.historyKey) return;
        try {
            const messages = this.getMessages();
            messages.push({
                sender,
                text,
                trace,
                timestamp: new Date().toISOString()
            });

            // Enforce size capping
            const capped = messages.slice(-this.MAX_HISTORY_MESSAGES);
            
            const envelope = {
                version: this.CURRENT_VERSION,
                messages: capped
            };

            localStorage.setItem(this.historyKey, JSON.stringify(envelope));

            // Notify other tabs via BroadcastChannel
            if (this.syncChannel) {
                this.syncChannel.postMessage({
                    type: 'history',
                    messages: capped
                });
            }
        } catch (e) {
            console.error("[ChatStore] Failed to save message in localStorage:", e);
        }
    }

    /**
     * Get the stored open state of the panel.
     * @returns {boolean} Whether the panel is currently toggled open
     */
    getPanelState() {
        if (!this.stateKey) return false;
        try {
            return localStorage.getItem(this.stateKey) === 'open';
        } catch (e) {
            return false;
        }
    }

    /**
     * Save the open state of the panel and sync across tabs.
     * @param {boolean} isOpen
     */
    setPanelState(isOpen) {
        if (!this.stateKey) return;
        try {
            const value = isOpen ? 'open' : 'closed';
            localStorage.setItem(this.stateKey, value);

            if (this.syncChannel) {
                this.syncChannel.postMessage({
                    type: 'state',
                    isOpen
                });
            }
        } catch (e) {
            console.error("[ChatStore] Failed to save panel state in localStorage:", e);
        }
    }

    /**
     * Wipe entire session history cleanly.
     */
    clearHistory() {
        if (!this.historyKey) return;
        try {
            localStorage.removeItem(this.historyKey);
            if (this.syncChannel) {
                this.syncChannel.postMessage({
                    type: 'history',
                    messages: []
                });
            }
        } catch (e) {
            console.error("[ChatStore] Failed to clear history:", e);
        }
    }

    /**
     * Reset corrupted values to prevent permanent lockout.
     */
    clearCorruptedHistory() {
        if (!this.historyKey) return;
        try {
            localStorage.removeItem(this.historyKey);
        } catch (e) {
            // ignore
        }
    }

    /**
     * Cleanup and close channels.
     */
    destroy() {
        if (this.syncChannel) {
            try {
                this.syncChannel.close();
            } catch (e) {
                // ignore
            }
        }
        this.syncCallback = null;
    }

    /* --- PRIVATE HELPERS --- */

    _validateAndMigrate() {
        if (!this.historyKey) return;
        try {
            const raw = localStorage.getItem(this.historyKey);
            if (!raw) return;

            const parsed = JSON.parse(raw);

            // Check if legacy flat array format exists
            if (Array.isArray(parsed)) {
                // Convert legacy array to the versioned envelope
                const migrated = {
                    version: this.CURRENT_VERSION,
                    messages: parsed.map(msg => ({
                        sender: msg.sender || 'bot',
                        text: msg.text || '',
                        trace: msg.trace || null,
                        timestamp: msg.timestamp || new Date().toISOString()
                    }))
                };
                localStorage.setItem(this.historyKey, JSON.stringify(migrated));
                console.log("[ChatStore] Successfully migrated legacy chat schema.");
                return;
            }

            // Check if envelope itself is malformed
            if (!parsed || typeof parsed !== 'object' || parsed.version === undefined) {
                this.clearCorruptedHistory();
            }
        } catch (e) {
            console.error("[ChatStore] Validation failed due to corrupted storage, resetting:", e);
            this.clearCorruptedHistory();
        }
    }

    _trimOldMessages() {
        if (!this.historyKey) return;
        try {
            const messages = this.getMessages();
            if (messages.length === 0) return;

            const now = new Date();
            const filtered = messages.filter(msg => {
                const ageMs = now - new Date(msg.timestamp);
                const ageDays = ageMs / (1000 * 60 * 60 * 24);
                return ageDays <= this.MAX_HISTORY_DAYS;
            });

            if (filtered.length !== messages.length) {
                const envelope = {
                    version: this.CURRENT_VERSION,
                    messages: filtered
                };
                localStorage.setItem(this.historyKey, JSON.stringify(envelope));
                console.log(`[ChatStore] Trimmed ${messages.length - filtered.length} stale messages older than 30 days.`);
            }
        } catch (e) {
            // ignore
        }
    }
}

const ChatStore = new ChatStoreClass();
export default ChatStore;
