// Dominara: browser-only interactions. Game rules remain in C# services.
(() => {
    'use strict';

    const search = document.getElementById('countrySearch');
    const select = document.getElementById('countryId');
    if (search && select) {
        search.addEventListener('input', () => {
            const q = search.value.trim().toLowerCase();
            const options = [...select.options].filter(o => o.value);
            // Browsers vary in how they render hidden <option>s.
            // Put the best match first by selecting it as the user types.
            const match = options.find(o => o.textContent.toLowerCase().includes(q));
            if (match && q) select.value = match.value;
        });
    }

    const share = document.querySelector('[data-copy-url]');
    share?.addEventListener('click', async () => {
        try {
            await navigator.clipboard.writeText(window.location.href);
            share.textContent = '✓ Link copied';
        } catch {
            window.prompt('Copy this spectator link:', window.location.href);
        }
    });

    const reinforcementForm = document.getElementById('reinforcement-form');
    if (reinforcementForm) {
        const required = Number(reinforcementForm.dataset.requiredTotal || 0);
        const fields = [...reinforcementForm.querySelectorAll('.dom-reinforcement-input')];
        const status = document.getElementById('allocation-total');
        function refresh() {
            const sum = fields.reduce((acc, field) => acc + Number(field.value || 0), 0);
            status.textContent = `${sum} / ${required} allocated`;
            status.style.color = sum === required ? '#61cbb0' : '#e5b969';
            return sum;
        }
        fields.forEach(field => field.addEventListener('input', refresh));
        reinforcementForm.addEventListener('submit', event => {
            if (refresh() !== required) {
                event.preventDefault();
                status.textContent += ' — the total must match exactly.';
            }
        });
        refresh();
    }

    // Avoid accidentally submitting human commands multiple times.
    document.querySelectorAll('form:not(#npc-simulation-form)').forEach(form => {
        form.addEventListener('submit', () => {
            const button = form.querySelector('button[type="submit"]');
            if (button) {
                button.disabled = true;
                button.style.cursor = 'wait';
            }
        });
    });

    const npcForm = document.getElementById('npc-simulation-form');
    if (!npcForm) return;

    const nextButton = document.getElementById('npc-step');
    const autoButton = document.getElementById('npc-auto');
    const progress = document.getElementById('npc-progress');
    const activity = document.getElementById('dom-event-list');
    let running = false;

    const delay = ms => new Promise(resolve => setTimeout(resolve, ms));

    function showEvent(ev) {
        if (!activity) return;
        const li = document.createElement('li');
        li.className = 'dom-event-live';
        const marker = document.createElement('div');
        marker.className = 'dom-event-marker';
        marker.textContent = ev.type === 'BattleResolved' ? '⚔' : ev.type === 'CountryConquered' ? '♛' : '◈';
        const content = document.createElement('div');
        const header = document.createElement('div');
        header.className = 'dom-event-head';
        const title = document.createElement('strong');
        title.textContent = ev.type || 'NPC Move';
        header.appendChild(title);
        const paragraph = document.createElement('p');
        paragraph.textContent = ev.description || '';
        content.append(header, paragraph);
        li.append(marker, content);
        activity.prepend(li);
        while (activity.children.length > 30) activity.lastElementChild.remove();
    }

    async function oneStep() {
        const data = new URLSearchParams(new FormData(npcForm));
        const response = await fetch(npcForm.action, {
            method: 'POST',
            headers: { 'Content-Type': 'application/x-www-form-urlencoded;charset=UTF-8' },
            body: data,
            credentials: 'same-origin'
        });
        const payload = await response.json();
        if (!response.ok) throw new Error(payload.error || 'NPC simulation failed.');
        for (const ev of payload.events || []) showEvent(ev);
        if (progress) progress.textContent = payload.message || payload.stepType || 'NPC step completed.';
        return Boolean(payload.finished || payload.humanTurn);
    }

    async function run(auto) {
        if (running) return;
        running = true;
        nextButton.disabled = true;
        autoButton.disabled = true;
        let steps = 0;
        let finished = false;
        try {
            // A generous safety cap protects the browser from an endless NPC loop.
            // Each iteration is still exactly one authoritative backend step.
            do {
                finished = await oneStep();
                steps++;
                if (!auto || finished) break;
                await delay(520);
            } while (steps < 120);

            if (progress && !finished && auto && steps >= 120)
                progress.textContent = '120 steps completed. Refresh and continue if NPCs remain.';

            // Reload once per manual step, or when fast-forward stops,
            // so all country counts and current-turn data are authoritative.
            window.location.assign(npcForm.dataset.gameUrl);
        } catch (err) {
            if (progress) progress.textContent = err.message || 'NPC action failed.';
            nextButton.disabled = false;
            autoButton.disabled = false;
            running = false;
        }
    }

    nextButton?.addEventListener('click', () => run(false));
    autoButton?.addEventListener('click', () => run(true));
})();
