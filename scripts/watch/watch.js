// The build watcher's page: reads a run's progress feed as the build writes it and shows the run as it goes.

const TickInterval = 1000;
const RunsInterval = 5000;
const SlowCheckSeconds = 30;
const RecentCount = 12;
const RunningCount = 40;
const RuntimeOrder = ['server', 'webassembly', 'auto-server', 'auto-webassembly', 'webkit', 'webview', 'android', 'server-early', 'webassembly-early'];
const SuiteTitles = { examples: "Examples' smoke checks", checks: 'Component checks', android: 'Android checks' };
const Glyphs = { passed: '✓', failed: '✗', running: '●', skipped: '–', pending: '○', stopped: '■', waiting: '○' };
const StateNames = { passed: 'Passed', failed: 'Failed', running: 'Running', skipped: 'Skipped', pending: 'Not started', stopped: 'Stopped', waiting: 'Waiting' };

/** A run as its feed tells it, folded from the feed's events in the order the build wrote them. */
class BuildRun {
    run = null;
    outcome = null;
    plan = [];
    steps = new Map();
    phase = null;
    projects = null;
    suites = new Map();
    checks = new Map();
    failures = [];
    recent = [];
    version = 0;

    apply(event) {
        const time = Date.parse(event.time);
        this.version++;

        switch (event.type) {
            case 'run':
                if (event.state === 'started') {
                    this.run = { ...event, startedAt: time };
                } else {
                    this.outcome = { state: event.state, at: time };
                }
                break;
            case 'plan':
                this.plan = event.steps ?? [];
                break;
            case 'step':
                this.#applyStep(event, time);
                break;
            case 'phase':
                this.phase = { name: event.name, at: time };
                break;
            case 'projects':
                this.projects = { total: event.total, expected: event.expected, startedAt: time, finished: [] };
                break;
            case 'project':
                this.projects?.finished.push({ ...event, at: time });
                break;
            case 'suite':
                this.#applySuite(event, time);
                break;
            case 'cases':
                this.#applyCases(event);
                break;
            case 'check':
                this.#applyCheck(event, time);
                break;
        }
    }

    /** The run's state: how it ended, or whether the process writing it is still going. */
    stateOf(isAlive) {
        return this.outcome?.state ?? (isAlive ? 'running' : this.run ? 'stopped' : 'waiting');
    }

    /** The step running now, if one is. */
    get currentStep() {
        return [...this.steps.values()].findLast(step => step.state === 'running') ?? null;
    }

    #applyStep(event, time) {
        if (event.state === 'started') {
            this.steps.set(event.name, { name: event.name, state: 'running', startedAt: time, expected: event.expected });
            this.phase = null;
            return;
        }

        const step = this.steps.get(event.name) ?? { name: event.name, startedAt: time };
        this.steps.set(event.name, { ...step, state: event.state, seconds: event.seconds, finishedAt: time });
    }

    #applySuite(event, time) {
        if (event.state === 'started') {
            // A suite started again is the next of several runs, whose checks replace the last one's.
            for (const [id, check] of this.checks) {
                if (check.suite === event.suite) {
                    this.checks.delete(id);
                }
            }

            this.suites.set(event.suite, { suite: event.suite, total: event.total, casesFinished: 0, startedAt: time, passed: 0, failed: 0, skipped: 0, finishedAt: null });
            return;
        }

        const suite = this.suites.get(event.suite);

        if (suite) {
            suite.finishedAt = time;
        }
    }

    // The runner counts a theory as one test case before it runs, though each of its rows runs as a check of its own, so a
    // suite's progress is the share of its test cases finished.
    #applyCases(event) {
        const suite = this.suites.get(event.suite);

        if (suite) {
            suite.casesFinished = event.finished;
            suite.total = event.total;
            suite.isCounted = true;
        }
    }

    #applyCheck(event, time) {
        let check = this.checks.get(event.id);

        if (!check) {
            check = { id: event.id, suite: event.suite, class: event.class, method: event.method, runtime: event.runtime, state: 'running', startedAt: time };
            this.checks.set(event.id, check);
        }

        if (event.state === 'started') {
            return;
        }

        check.state = event.state;
        check.seconds = event.seconds;
        check.message = event.message;
        check.finishedAt = time;

        const suite = this.suites.get(event.suite);

        if (suite && event.state in suite) {
            suite[event.state]++;
        }

        this.recent.unshift(check);
        this.recent.length = Math.min(this.recent.length, RecentCount);

        if (event.state === 'failed') {
            this.failures.push(check);
        }
    }
}

/** Reads one run's feed from where it last stopped, a request at a time. */
class FeedReader {
    #id;
    #offset = 0;

    constructor(id) {
        this.#id = id;
    }

    get id() {
        return this.#id;
    }

    /** The events written since the last read, whether the run's process is still going, and whether the feed began again. */
    async readAsync() {
        const response = await fetch(`/feed?run=${encodeURIComponent(this.#id)}&from=${this.#offset}`, { cache: 'no-store' });

        if (!response.ok) {
            throw new Error(`The feed answered ${response.status}.`);
        }

        const text = await response.text();
        const next = Number(response.headers.get('X-Next-Offset') ?? this.#offset);
        const isRestarted = next < this.#offset;
        this.#offset = next;

        const events = [];

        for (const line of text.split('\n')) {
            if (!line.trim()) {
                continue;
            }

            try {
                events.push(JSON.parse(line));
            } catch {
                // A line the build cut short has nothing to show.
            }
        }

        return { events, isAlive: response.headers.get('X-Run-Alive') === '1', isRestarted };
    }
}

/** Formats a number of seconds as a reader reads a duration. */
function formatDuration(seconds) {
    if (seconds == null || !Number.isFinite(seconds)) {
        return '';
    }

    const whole = Math.max(0, Math.round(seconds));

    if (whole < 60) {
        return `${whole} s`;
    }

    const hours = Math.floor(whole / 3600);
    const minutes = Math.floor((whole % 3600) / 60);
    const rest = String(whole % 60).padStart(2, '0');

    return hours > 0 ? `${hours}:${String(minutes).padStart(2, '0')}:${rest}` : `${minutes}:${rest}`;
}

function escape(text) {
    return String(text ?? '').replace(/[&<>"']/g, character => `&#${character.charCodeAt(0)};`);
}

function stateBadge(state) {
    return `<span class="state" data-state="${state}"><span class="glyph" aria-hidden="true">${Glyphs[state] ?? ''}</span>${StateNames[state] ?? state}</span>`;
}

function checkName(check) {
    const name = check.class ? `${check.class.replace('+', ' › ')} › ${check.method}` : check.method;
    return `<span class="check-name">${escape(name)}${check.runtime ? ` <span class="runtime">[${escape(check.runtime)}]</span>` : ''}</span>`;
}

function glyph(state) {
    return `<span class="glyph" data-state="${state}" aria-label="${StateNames[state] ?? state}">${Glyphs[state] ?? ''}</span>`;
}

/** Splits a check's class into the group the grid shows it under and the row it takes. */
function placeOf(check) {
    const [outer, ...inner] = (check.class ?? 'Other').split('+');
    const group = outer.replace(/Tests$/, '');

    return { group, row: inner.length > 0 ? inner.join(' › ') : group };
}

/** The page: draws a run from its state as the feed changes it and as the clock goes. */
class Dashboard {
    #elements;
    #renderedFailures = 0;
    #gridVersion = -1;
    #selectedCell = null;
    #cells = new Map();

    constructor(document) {
        const byId = id => document.getElementById(id);
        this.#elements = {
            state: byId('run-state'),
            command: byId('run-command'),
            facts: byId('run-facts'),
            steps: byId('steps'),
            phase: byId('phase'),
            projectsSection: byId('projects-section'),
            projectsProgress: byId('projects-progress'),
            projects: byId('projects'),
            suitesSection: byId('suites-section'),
            suites: byId('suites'),
            columns: byId('checks-columns'),
            failures: byId('failures'),
            failuresCount: byId('failures-count'),
            failuresEmpty: byId('failures-empty'),
            running: byId('running'),
            runningCount: byId('running-count'),
            recent: byId('recent'),
            gridSection: byId('grid-section'),
            grid: byId('grid'),
            cellDetail: byId('cell-detail'),
        };

        this.#elements.grid.addEventListener('click', event => {
            const button = event.target.closest('button[data-cell]');

            if (!button) {
                return;
            }

            this.#selectedCell = this.#selectedCell === button.dataset.cell ? null : button.dataset.cell;

            for (const cell of this.#elements.grid.querySelectorAll('button[data-cell]')) {
                cell.setAttribute('aria-pressed', String(cell.dataset.cell === this.#selectedCell));
            }

            this.#renderCellDetail();
        });
    }

    /** Forgets what was drawn of the run before, as another run is chosen. */
    reset() {
        this.#elements.failures.replaceChildren();
        this.#renderedFailures = 0;
        this.#gridVersion = -1;
        this.#selectedCell = null;
    }

    render(buildRun, isAlive, place, now) {
        const state = buildRun.stateOf(isAlive);
        this.#renderRun(buildRun, state, place, now);
        this.#renderSteps(buildRun, state, now);
        this.#renderProjects(buildRun, now);
        this.#renderSuites(buildRun, now);
        this.#renderChecks(buildRun, now);
        this.#renderGrid(buildRun);
        this.#renderTitle(buildRun, state);
    }

    #renderRun(buildRun, state, place, now) {
        const { run, outcome } = buildRun;
        this.#elements.state.dataset.state = state;
        this.#elements.state.textContent = StateNames[state];

        if (!run) {
            this.#elements.command.textContent = 'No run yet';
            this.#elements.facts.textContent = 'Start a gate or a build action, and it shows here as it goes.';
            return;
        }

        this.#elements.command.textContent = run.command ?? 'A build run';
        const end = outcome?.at ?? (state === 'running' ? now : null);
        const facts = [
            run.commit,
            place,
            `started ${new Date(run.startedAt).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })}`,
            end ? `${state === 'running' ? 'running for' : 'took'} ${formatDuration((end - run.startedAt) / 1000)}` : null,
        ];
        this.#elements.facts.textContent = facts.filter(Boolean).join(' · ');
    }

    #renderSteps(buildRun, state, now) {
        const names = [...new Set([...buildRun.plan, ...buildRun.steps.keys()])];
        const isOver = state !== 'running';

        this.#elements.steps.innerHTML = names.map(name => {
            const step = buildRun.steps.get(name);
            const stepState = step?.state ?? 'pending';
            let time = '';

            if (stepState === 'running') {
                const elapsed = (now - step.startedAt) / 1000;
                time = step.expected ? `${formatDuration(elapsed)} of about ${formatDuration(step.expected)}` : formatDuration(elapsed);
            } else if (step) {
                time = formatDuration(step.seconds);
            } else if (isOver) {
                time = 'not run';
            }

            return `<li data-state="${stepState}"><span class="step-name">${escape(name)}</span><span class="step-time">${StateNames[stepState]}${time ? ` · ${time}` : ''}</span></li>`;
        }).join('');

        const current = buildRun.currentStep;
        const phase = buildRun.phase;
        this.#elements.phase.hidden = !(current && phase);

        if (current && phase) {
            this.#elements.phase.innerHTML = `${escape(current.name)}: <strong>${escape(phase.name)}</strong> · for ${formatDuration((now - phase.at) / 1000)}`;
        }
    }

    #renderProjects(buildRun, now) {
        const projects = buildRun.projects;
        this.#elements.projectsSection.hidden = !projects;

        if (!projects) {
            return;
        }

        const failed = projects.finished.filter(project => project.state === 'failed').length;
        const tests = projects.finished.reduce((sum, project) => sum + (project.tests ?? 0), 0);
        const failedTests = projects.finished.reduce((sum, project) => sum + (project.failed ?? 0), 0);
        const elapsed = (now - projects.startedAt) / 1000;
        const left = projects.expected && projects.finished.length < projects.total ? projects.expected - elapsed : null;
        const share = count => `${projects.total ? (100 * count) / projects.total : 0}%`;

        this.#elements.projectsProgress.innerHTML = `
            <div class="progress">
                <div class="progress-label">
                    <span><strong>${projects.finished.length}</strong> of ${projects.total} projects · ${tests.toLocaleString()} tests${failedTests ? `, <strong data-state="failed">${failedTests} failed</strong>` : ''}</span>
                    <span class="muted">${left == null ? '' : left > 0 ? `about ${formatDuration(left)} left` : 'past last time'}</span>
                </div>
                <div class="bar" role="img" aria-label="${projects.finished.length} of ${projects.total} projects finished, ${failed} failed">
                    <span class="passed" style="inline-size: ${share(projects.finished.length - failed)}"></span><span class="failed" style="inline-size: ${share(failed)}"></span>
                </div>
            </div>`;

        this.#elements.projects.innerHTML = [...projects.finished].reverse().map(project => `
            <li>${glyph(project.state)}<span class="project-name" title="${escape(project.name)}">${escape(project.name)}</span>
            <span class="elapsed">${project.failed ? `${project.failed} of ${project.tests} failed` : `${project.tests} tests`} · ${formatDuration(project.seconds)}</span></li>`).join('');
    }

    #renderSuites(buildRun, now) {
        const suites = [...buildRun.suites.values()];
        this.#elements.suitesSection.hidden = suites.length === 0;
        this.#elements.columns.hidden = suites.length === 0;

        this.#elements.suites.innerHTML = suites.map(suite => {
            const done = suite.passed + suite.failed + suite.skipped;
            // A feed written before the build counted test cases has the checks alone to go by.
            const finished = suite.isCounted ? suite.casesFinished : done;
            const fraction = suite.finishedAt ? 1 : Math.min(finished / Math.max(suite.total, 1), 1);
            const elapsed = ((suite.finishedAt ?? now) - suite.startedAt) / 1000;
            const left = !suite.finishedAt && fraction >= 0.02 ? (elapsed / fraction) - elapsed : null;
            const share = count => `${done ? 100 * fraction * (count / done) : 0}%`;
            const tail = suite.finishedAt ? `took ${formatDuration(elapsed)}` : left != null ? `about ${formatDuration(left)} left` : `${formatDuration(elapsed)} so far`;

            return `
                <div class="progress">
                    <div class="progress-label">
                        <span><strong>${escape(SuiteTitles[suite.suite] ?? suite.suite)}</strong> · ${Math.round(100 * fraction)}% · ${done.toLocaleString()} checks${suite.failed ? ` · <strong data-state="failed">${suite.failed} failed</strong>` : ''}${suite.skipped ? ` · ${suite.skipped} skipped` : ''}</span>
                        <span class="muted">${tail}</span>
                    </div>
                    <div class="bar" role="img" aria-label="${Math.round(100 * fraction)}% done, ${done} checks finished: ${suite.passed} passed, ${suite.failed} failed, ${suite.skipped} skipped">
                        <span class="passed" style="inline-size: ${share(suite.passed)}"></span><span class="failed" style="inline-size: ${share(suite.failed)}"></span><span class="skipped" style="inline-size: ${share(suite.skipped)}"></span>
                    </div>
                </div>`;
        }).join('');
    }

    #renderChecks(buildRun, now) {
        const failures = buildRun.failures;
        this.#elements.failuresCount.textContent = failures.length;
        this.#elements.failuresEmpty.hidden = failures.length > 0;

        // Failures are only ever added, so the ones drawn keep whatever a reader opened of them.
        for (const check of failures.slice(this.#renderedFailures)) {
            const item = document.createElement('li');
            item.innerHTML = `<details><summary>${glyph('failed')} ${checkName(check)} <span class="elapsed">${formatDuration(check.seconds)}</span></summary><pre>${escape(check.message)}</pre></details>`;
            this.#elements.failures.append(item);
        }

        this.#renderedFailures = failures.length;

        const running = [...buildRun.checks.values()].filter(check => check.state === 'running').sort((first, second) => first.startedAt - second.startedAt);
        this.#elements.runningCount.textContent = running.length;
        this.#elements.running.innerHTML = running.slice(0, RunningCount).map(check => {
            const elapsed = (now - check.startedAt) / 1000;
            return `<li>${glyph('running')}${checkName(check)}<span class="elapsed${elapsed > SlowCheckSeconds ? ' slow' : ''}">${formatDuration(elapsed)}</span></li>`;
        }).join('') + (running.length > RunningCount ? `<li class="empty">and ${running.length - RunningCount} more</li>` : '');

        this.#elements.recent.innerHTML = buildRun.recent.map(check =>
            `<li>${glyph(check.state)}${checkName(check)}<span class="elapsed">${formatDuration(check.seconds)}</span></li>`).join('');
    }

    #renderGrid(buildRun) {
        if (this.#gridVersion === buildRun.version) {
            return;
        }

        this.#gridVersion = buildRun.version;
        const checks = [...buildRun.checks.values()];
        this.#elements.gridSection.hidden = checks.length === 0;

        if (checks.length === 0) {
            return;
        }

        const runtimes = [...new Set(checks.map(check => check.runtime ?? ''))].sort((first, second) => {
            const order = runtime => (RuntimeOrder.includes(runtime) ? RuntimeOrder.indexOf(runtime) : runtime ? RuntimeOrder.length : RuntimeOrder.length + 1);
            return order(first) - order(second) || first.localeCompare(second);
        });

        const groups = new Map();
        this.#cells = new Map();

        for (const check of checks) {
            const { group, row } = placeOf(check);
            const key = `${group}|${row}|${check.runtime ?? ''}`;

            if (!groups.has(group)) {
                groups.set(group, new Set());
            }

            groups.get(group).add(row);

            if (!this.#cells.has(key)) {
                this.#cells.set(key, []);
            }

            this.#cells.get(key).push(check);
        }

        const focusedCell = document.activeElement?.dataset?.cell;
        const header = `<thead><tr><th scope="col">Component</th>${runtimes.map(runtime => `<th scope="col">${escape(runtime || 'any')}</th>`).join('')}</tr></thead>`;
        const body = [...groups.keys()].sort().map(group => {
            const rows = [...groups.get(group)].sort().map(row => {
                const cells = runtimes.map(runtime => this.#renderCell(`${group}|${row}|${runtime}`, row, runtime)).join('');
                return `<tr><th scope="row">${escape(row)}</th>${cells}</tr>`;
            }).join('');

            return `<tbody><tr class="group"><th colspan="${runtimes.length + 1}" scope="rowgroup">${escape(group)}</th></tr>${rows}</tbody>`;
        }).join('');

        this.#elements.grid.innerHTML = header + body;

        if (focusedCell) {
            this.#elements.grid.querySelector(`button[data-cell="${CSS.escape(focusedCell)}"]`)?.focus();
        }

        this.#renderCellDetail();
    }

    #renderCell(key, row, runtime) {
        const checks = this.#cells.get(key);

        if (!checks) {
            return '<td></td>';
        }

        const count = state => checks.filter(check => check.state === state).length;
        const failed = count('failed');
        const running = count('running');
        const passed = count('passed');
        const skipped = count('skipped');
        const state = failed ? 'failed' : running ? 'running' : passed ? 'passed' : 'skipped';
        const label = `${row} in ${runtime || 'any runtime'}: ${[passed && `${passed} passed`, failed && `${failed} failed`, running && `${running} running`, skipped && `${skipped} skipped`].filter(Boolean).join(', ')}`;
        const shown = failed ? `${failed}/${checks.length}` : `${checks.length}`;

        return `<td><button type="button" data-cell="${escape(key)}" data-state="${state}" aria-pressed="${this.#selectedCell === key}" aria-label="${escape(label)}" title="${escape(label)}"><span aria-hidden="true">${Glyphs[state]}</span><span aria-hidden="true">${shown}</span></button></td>`;
    }

    #renderCellDetail() {
        const checks = this.#selectedCell ? this.#cells.get(this.#selectedCell) : null;
        this.#elements.cellDetail.hidden = !checks;

        if (!checks) {
            return;
        }

        const [group, row, runtime] = this.#selectedCell.split('|');
        const order = { failed: 0, running: 1, passed: 2, skipped: 3 };
        const items = [...checks].sort((first, second) => order[first.state] - order[second.state] || first.method.localeCompare(second.method)).map(check => {
            const firstLine = check.message ? escape(check.message.split('\n')[0]) : '';
            return `<li>${glyph(check.state)}<span class="check-name">${escape(check.method)}</span><span class="elapsed">${formatDuration(check.seconds)}</span>${firstLine ? `<span class="elapsed">${firstLine}</span>` : ''}</li>`;
        }).join('');

        this.#elements.cellDetail.innerHTML = `<h3>${escape(group)} › ${escape(row)} in ${escape(runtime || 'any runtime')}</h3><ol>${items}</ol>`;
    }

    #renderTitle(buildRun, state) {
        const suite = [...buildRun.suites.values()].findLast(candidate => !candidate.finishedAt);
        const step = buildRun.currentStep;
        const failures = buildRun.failures.length;
        let progress = step?.name ?? StateNames[state];

        if (suite) {
            const finished = suite.isCounted ? suite.casesFinished : suite.passed + suite.failed + suite.skipped;
            progress = `${Math.min(Math.round((100 * finished) / Math.max(suite.total, 1)), 100)}%`;
        } else if (step && buildRun.projects && buildRun.projects.finished.length < buildRun.projects.total) {
            progress = `${step.name} ${buildRun.projects.finished.length}/${buildRun.projects.total}`;
        }

        document.title = `${Glyphs[state]} ${progress}${failures ? ` ✗${failures}` : ''} · Forma build`;
    }
}

/** The page's loop: lists the runs, follows the one chosen and draws it every tick. */
class Watcher {
    #dashboard;
    #select;
    #follow;
    #runs = [];
    #reader = null;
    #buildRun = new BuildRun();
    #isAlive = false;
    #isReading = false;

    constructor(document) {
        this.#dashboard = new Dashboard(document);
        this.#select = document.getElementById('run-select');
        this.#follow = document.getElementById('run-follow');

        this.#select.addEventListener('change', () => {
            this.#follow.checked = this.#select.value === this.#runs[0]?.id;
            this.#choose(this.#select.value);
        });

        this.#follow.addEventListener('change', () => {
            if (this.#follow.checked && this.#runs[0]) {
                this.#choose(this.#runs[0].id);
            }
        });
    }

    async startAsync() {
        await this.#listRunsAsync();
        setInterval(() => this.#listRunsAsync(), RunsInterval);
        setInterval(() => this.#tickAsync(), TickInterval);
        await this.#tickAsync();
    }

    async #listRunsAsync() {
        try {
            const response = await fetch('/runs', { cache: 'no-store' });
            this.#runs = await response.json();
        } catch {
            return;
        }

        const chosen = this.#reader?.id;
        this.#select.replaceChildren(...this.#runs.map(run => {
            const time = run.time ? new Date(run.time).toLocaleString([], { month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit' }) : '';
            const option = new Option(`${time} · ${run.command ?? 'a build run'} · ${run.place} · ${StateNames[run.state] ?? run.state}`, run.id);
            option.selected = run.id === chosen;
            return option;
        }));

        const newest = this.#runs[0]?.id;

        if (newest && (!chosen || (this.#follow.checked && newest !== chosen))) {
            this.#choose(newest);
        }
    }

    #choose(id) {
        if (this.#reader?.id === id) {
            return;
        }

        this.#reader = new FeedReader(id);
        this.#buildRun = new BuildRun();
        this.#isAlive = false;
        this.#dashboard.reset();
        this.#select.value = id;
        this.#tickAsync();
    }

    async #tickAsync() {
        if (this.#reader && !this.#isReading) {
            const reader = this.#reader;
            this.#isReading = true;

            try {
                const { events, isAlive, isRestarted } = await reader.readAsync();

                // A run chosen while the read was going is read from its own start instead.
                if (reader === this.#reader) {
                    if (isRestarted) {
                        this.#buildRun = new BuildRun();
                        this.#dashboard.reset();
                    }

                    for (const event of events) {
                        this.#buildRun.apply(event);
                    }

                    this.#isAlive = isAlive;
                }
            } catch {
                // The watcher stopping or a feed removed leaves the page as it last was.
            } finally {
                this.#isReading = false;
            }
        }

        const place = this.#runs.find(run => run.id === this.#reader?.id)?.place;
        this.#dashboard.render(this.#buildRun, this.#isAlive, place, Date.now());
    }
}

new Watcher(document).startAsync();
