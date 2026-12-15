const fs = require('fs');
const path = require('path');

function readCsv(name) {
    const lines = fs.readFileSync(path.join(__dirname, name), 'utf8').trim().split(/\r?\n/);
    const [header, ...records] = lines;
    const columns = header.split(',');
    return records.map(line => Object.fromEntries(line.split(',').map((field, index) => [columns[index], field])));
}

const roster = readCsv('plantel-unity.csv');
const duels = readCsv('duelos-unity.csv');
const names = roster.map(row => row.fighter);
const policies = ['presion', 'distancia', 'respuesta'];
const maxHp = Object.fromEntries(roster.map(row => [row.fighter, +row.hp]));
const lifeShare = (row, slot) => +row['p' + slot + '_remaining'] / maxHp[row['p' + slot]];

function headToHead(a, b, fights = duels) {
    const tally = { wins: 0, losses: 0, draws: 0, unresolved: 0 };
    for (const match of fights) {
        if (!((match.p1 === a && match.p2 === b) || (match.p1 === b && match.p2 === a))) continue;
        const winner = +match.winner;
        if (winner < 0) tally.unresolved++;
        else if (winner === 0) tally.draws++;
        else if (match['p' + winner] === a) tally.wins++;
        else tally.losses++;
    }
    return tally;
}

function stats(fighter, matches = duels) {
    const rows = matches.filter(row => row.p1 !== row.p2 && (row.p1 === fighter || row.p2 === fighter));
    const s = { wins: 0, losses: 0, draws: 0, unresolved: 0, heal: 0, bite: 0, special: 0, heals: 0, lead: 0, trail: 0, closeAtCutoff: 0 };
    for (const row of rows) {
        const seat = row.p1 === fighter ? 1 : 2;
        if (+row.winner < 0) {
            s.unresolved++;
            const delta = lifeShare(row, seat) - lifeShare(row, 3-seat);
            if(delta >= 0.1) s.lead++;
            else if(delta <= -0.1) s.trail++;
            else s.closeAtCutoff++;
        }
        else if (+row.winner === 0) s.draws++;
        else if (+row.winner === seat) s.wins++;
        else s.losses++;
        s.heal += +row['p' + seat + '_healed'];
        s.bite += +row['p' + seat + '_bite'];
        s.special += +row['p' + seat + '_special'];
        s.heals += +row['p' + seat + '_heal'];
    }
    s.total = rows.length;
    s.meanHeal = s.total ? +(s.heal / s.total).toFixed(1) : 0;
    s.winDecided = s.wins + s.losses ? +(100 * s.wins / (s.wins + s.losses)).toFixed(1) : null;
    return s;
}

const byOutcome = {};
const byPolicy = {};
for (const match of duels) {
    byOutcome[match.termination] = (byOutcome[match.termination] || 0) + 1;
    byPolicy[match.policy] = (byPolicy[match.policy] || 0) + 1;
}
const aggregate = {
    total: duels.length,
    uniquePairs: new Set(duels.map(d => [d.p1, d.p2].sort().join('|'))).size,
    outcomes: byOutcome,
    policies: byPolicy,
    slots: [1, 2].map(slot => duels.filter(d => +d.winner === slot).length),
    duration: duels.reduce((sum, d) => sum + +d.seconds, 0),
    commands: Object.fromEntries(['bite', 'special', 'heal', 'jumps', 'crouches', 'sprints'].map(action => [
        action, duels.reduce((sum, duel) => sum + +duel['p1_' + action] + +duel['p2_' + action], 0)
    ])),
    roster: roster.map(row => ({
        ...row,
        overall: stats(row.fighter),
        styles: Object.fromEntries(policies.map(p => [p, stats(row.fighter, duels.filter(d => d.policy === p))])),
        mirror: [1,2,0,-1].map(slot => duels.filter(d => d.p1===row.fighter && d.p2===row.fighter && +d.winner===slot).length),
        matrix: Object.fromEntries(names.filter(n => n !== row.fighter).map(n => [n, headToHead(row.fighter, n)]))
    }))
};
fs.writeFileSync(path.join(__dirname, 'resumen.json'), JSON.stringify(aggregate, null, 2));
console.log(JSON.stringify({total: aggregate.total, uniquePairs: aggregate.uniquePairs, outcomes: byOutcome, policies: byPolicy, slots: aggregate.slots, roster: aggregate.roster.map(r => [r.fighter, r.overall, Object.fromEntries(Object.entries(r.styles).map(([k,v])=>[k,[v.wins,v.losses,v.draws,v.unresolved]]))])}, null, 2));
