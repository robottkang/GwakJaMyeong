const fs = require('node:fs');
const path = require('node:path');

const project = path.resolve(process.argv[2] || path.join(__dirname, '..'));
const cardFolder = path.join(project, 'Assets/ScriptableObjects/CardData');
const source = fs.readFileSync(path.join(project, 'Assets/Scripts/Realtime/Card/CardData.cs'), 'utf8');
const enumBody = source.match(/\benum\s+CardCode\s*\{([^}]+)\}/)?.[1];
if (!enumBody) throw new Error('CardCode 열거형을 찾을 수 없습니다.');

const codes = enumBody.replace(/\/\/[^\n]*/g, '').split(',').map(code => code.trim()).filter(Boolean);
if (!codes.every(code => /^[A-Za-z_]\w*$/.test(code)) || new Set(codes).size !== codes.length) {
    throw new Error('CardCode 선언 형식이 바뀌었습니다. 숫자와 이름 매핑을 확인해 주세요.');
}

// Unity folds long double-quoted strings onto indented continuation lines.
function readCard(file) {
    const yaml = fs.readFileSync(path.join(cardFolder, file), 'utf8').replace(/\r?\n    +/g, ' ');
    function field(key, optional = false) {
        const line = yaml.split(/\r?\n/).find(row => row.startsWith('  ' + key + ':'));
        if (!line && !optional) throw new Error(file + ' 필드 누락: ' + key);
        const value = line ? line.slice(key.length + 3).trim() : '';
        return value.startsWith('"') ? JSON.parse(value) : value;
    }
    function number(key) {
        const value = field(key);
        if (!/^-?\d+$/.test(value)) throw new Error(file + ' 정수 오류: ' + key);
        return Number(value);
    }
    const index = number('cardCode');
    if (!codes[index]) throw new Error(file + ' CardCode 범위 오류');
    return {
        code: codes[index],
        name: field('m_Name'),
        attack: number('attack'),
        guardPoint: number('guardPoint'),
        damage: number('damage'),
        requiredPosture: number('requiredPosture'),
        finishingPosture: number('finishingPosture'),
        cardText: field('cardText', true)
    };
}

const cards = fs.readdirSync(cardFolder).filter(file => file.endsWith('.asset')).map(readCard);
if (cards.length !== codes.length || new Set(cards.map(card => card.code)).size !== codes.length) {
    throw new Error('카드 에셋과 CardCode가 일대일로 대응하지 않습니다.');
}
cards.sort((left, right) => codes.indexOf(left.code) - codes.indexOf(right.code));
const target = path.join(__dirname, 'cards.json');
fs.writeFileSync(target + '.tmp', JSON.stringify({ cards }, null, 2) + '\n', 'utf8');
fs.renameSync(target + '.tmp', target);
console.log('카드 ' + cards.length + '종을 cards.json에 저장했습니다. 서버 재시작 시 SQLite에 반영됩니다.');
