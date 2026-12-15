const fs = require('fs');
const path = require('path');
require('./resumir-duelos.cjs');
const a = JSON.parse(fs.readFileSync(path.join(__dirname, 'resumen.json'), 'utf8'));
const fmt = n => new Intl.NumberFormat('es-ES', { maximumFractionDigits: 2 }).format(n);
const alias = name => name === 'Modelo_PruebaRig' ? 'Modelo (Glitch)' : name;
const byName = name => a.roster.find(r => r.fighter === name);

const out = [];
const write = (...lines) => out.push(...lines);
const tuple = s => `${s.wins}–${s.losses}–${s.draws + s.unresolved}`;
const table = (cols, rows) => write('| ' + cols.join(' | ') + ' |', '| ' + cols.map((_,i)=>i ? '---:' : '---').join(' | ') + ' |',
    ...rows.map(r => '| ' + r.join(' | ') + ' |'), '');

write('# Estudio de equilibrio de Perretes', '', '## Qué se probó', '');
write(`Corrí **${a.total} duelos automatizados en Unity** con el plantel de seis perros de la escena del menú. Cubrí ${a.uniquePairs}/21 cruces, incluidos los seis espejos. Los cruces se repitieron intercambiando P1 y P2 bajo tres políticas de bot: presión, distancia y respuesta.`, '');
write('El escenario fue Cañón del Desierto, en versus local. Los bots usaron el movimiento y las habilidades del juego, con carrera, sprint, agacharse, saltos y ataques. Las políticas cambian cuándo acercarse, saltar, usar proyectiles o curarse. Distancia y respuesta intentan disputar la bandera si hay una oportunidad. Los ataques usan la entrada de combate del juego y las teclas se simulan para el movimiento. Las combinaciones de personajes son exhaustivas; las secuencias de acciones y tiempos posibles no lo son.', '');
write('La prueba activa muerte súbita a los **32 segundos** y corta las rondas a los **46 segundos** de simulación si el juego no declara ganador. Es un formato de comparación más corto que una partida normal. Los resultados sin ganador se mantienen como tales. Para comparar esos finales se observa el porcentaje de vida, con una diferencia mínima de 10 puntos porcentuales para señalar ventaja. Esa ventaja no cuenta como victoria.', '');
write(`Resultados globales: **${a.outcomes.ko || 0} por K.O.**, **${a.outcomes.sudden || 0} en muerte súbita**, **${a.outcomes.draw || 0} empates** y **${a.outcomes.unresolved || 0} sin resolver**. Sumaron ${fmt(a.duration/60)} minutos de tiempo simulado. Los bots lanzaron ${a.commands.bite} ataques básicos, ${a.commands.special} especiales y ${a.commands.heal} curaciones aceptadas. Emitieron además ${a.commands.jumps} órdenes de salto, ${a.commands.crouches} de agacharse y ${a.commands.sprints} de sprint; una orden puede no ejecutarse si el perro estaba bloqueado.`, '');

write('## Estadísticas cargadas en Unity', '');
table(['Perro','Vida','Velocidad base','Sprint','Altura de salto','Resistencia al empuje','Daño básico'],
    a.roster.map(r=>[alias(r.fighter),r.hp,fmt(r.walk),fmt(r.dash),fmt(r.jump),fmt(r.resistance),fmt(r.bite)]));
write('La resistencia es un multiplicador de la resistencia al empuje del perfil (mayor valor implica menor impulso para el mismo golpe). Las barras del selector son visuales; la tabla recoge los valores efectivos de los prefabs.', '');

write('## Resultados sin contar los espejos', '');
table(['Perro','Ganadas','Perdidas','Empates','Sin resolver','Por delante al corte','Por detrás al corte','Curación media (HP)'],
    a.roster.map(r=>[alias(r.fighter),r.overall.wins,r.overall.losses,r.overall.draws,r.overall.unresolved,r.overall.lead,r.overall.trail,fmt(r.overall.meanHeal)]));
write('La curación media incluye duelos donde el perro no llegó a curarse. Un perro con más HP recuperados también puede haber recibido más daño. Este dato sirve para detectar cuánto se usa el recurso, con los resultados y el estado de cada duelo como contexto.', '');
write('### Por estilo', '', 'Cada celda indica **ganadas–perdidas–sin ganador**, excluidos los espejos.', '');
table(['Perro','Presión','Distancia','Respuesta'],a.roster.map(r=>[alias(r.fighter),tuple(r.styles.presion),tuple(r.styles.distancia),tuple(r.styles.respuesta)]));
write('### Matriz de los 21 cruces', '', 'Lee cada cruce desde el perro de la fila. Fuera de la diagonal se muestra **victorias–derrotas–sin ganador**. En la diagonal se muestra **victorias P1–victorias P2–sin ganador**.', '');
table(['Perro',...a.roster.map(r=>alias(r.fighter))],a.roster.map(r=>[alias(r.fighter), ...a.roster.map(o =>
    o===r?`${r.mirror[0]}–${r.mirror[1]}–${r.mirror[2]+r.mirror[3]}`:tuple(r.matrix[o.fighter]))]));
write('### Mordiscos necesarios desde vida completa', '',
    'Este cálculo usa daño básico, sin habilidades, curación ni caída del escenario. Permite distinguir una diferencia de números base de una ventaja conseguida al ejecutar el kit.', '');
table(['Ataca', ...a.roster.map(r=>alias(r.fighter))],a.roster.map(r=>[alias(r.fighter),...a.roster.map(o=>Math.ceil(+o.hp / +r.bite))]));
write('## Lectura por perro y cambios que probaría', '');
const notes=path.join(__dirname,'notas-conclusiones.md');
if(fs.existsSync(notes))write(fs.readFileSync(notes,'utf8').trim(),'');
write('## Límites de la prueba', '',
    '- Son duelos de bots en una sola arena y con un reloj corto. La muestra sirve para priorizar pruebas humanas, no para estimar un porcentaje competitivo real.',
    '- Los bots conocen la posición del rival. Algunos ataques se limitan contra Nordin invisible, pero la sorpresa y la lectura humana de la silueta se representan solo en parte. El alcance real, el empuje y las colisiones sí pasan por Unity.',
    '- Los bots no recorren todas las combinaciones de mando, amagos, ángulos de lanzamiento o pactos de cooperación que puede hacer una persona. Tampoco simulan latencia ni partidas online de tres o cuatro jugadores.',
    '- La consola mostró avisos del sistema de partículas de impacto de los proyectiles de Dafne. El aviso ocurre después de aplicar daño y no interrumpió la serie. Es un problema visual separado del equilibrio.', '');
write('## Datos', '', '- [Registro de duelos de Unity](duelos-unity.csv)', '- [Plantel efectivo](plantel-unity.csv)',
    '- [Resumen calculado](resumen.json)', '- [Código de la simulación](simulador-unity.cs.txt)', '- [Agregación reproducible](resumir-duelos.cjs)', '');
fs.writeFileSync(path.join(__dirname, 'estudio-equilibrio-perretes.md'), out.join('\n'));
