import { test } from 'node:test';
import assert from 'node:assert/strict';
import { cpSync, mkdtempSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { inspect, runUpgrade } from '../server/upgrade.mjs';
import { openDatabase, getSetting, setSetting } from '../server/db.mjs';

test('Server and dashboard upgrades preserve the same settings and built-in skins', async (t) => {
    const modDir = mkdtempSync(join(tmpdir(), 'dacard-empty-mod-'));
    t.after(() => rmSync(modDir, { recursive: true, force: true }));
    cpSync(new URL('../../DaCard.Server/defaults/', import.meta.url), join(modDir, 'defaults'), { recursive: true });

    assert.equal(inspect(modDir).databaseExists, false);
    await runUpgrade({ modDir, by: 'server' });
    const { paths, schemaSteps } = inspect(modDir);
    assert.deepEqual(schemaSteps, []);
    const db = openDatabase(paths.dbFile);
    try {
        assert.ok(getSetting(db, 'loot'));
        setSetting(db, 'loot', { cardPercent: 13 });
    } finally { db.close(); }

    await runUpgrade({ modDir, by: 'dashboard' });
    const check = openDatabase(paths.dbFile, { readOnly: true });
    try {
        assert.deepEqual(getSetting(check, 'loot'), { cardPercent: 13 });
        assert.equal(check.prepare('SELECT COUNT(*) AS n FROM skins WHERE builtin = 1').get().n, 6);
        assert.equal(check.prepare('PRAGMA integrity_check').get().integrity_check, 'ok');
    } finally { check.close(); }
});
