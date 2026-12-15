# Estudio de equilibrio de Perretes

## Qué se probó

Corrí **126 duelos automatizados en Unity** con el plantel de seis perros de la escena del menú. Cubrí 21/21 cruces, incluidos los seis espejos. Los cruces se repitieron intercambiando P1 y P2 bajo tres políticas de bot: presión, distancia y respuesta.

El escenario fue Cañón del Desierto, en versus local. Los bots usaron el movimiento y las habilidades del juego, con carrera, sprint, agacharse, saltos y ataques. Las políticas cambian cuándo acercarse, saltar, usar proyectiles o curarse. Distancia y respuesta intentan disputar la bandera si hay una oportunidad. Los ataques usan la entrada de combate del juego y las teclas se simulan para el movimiento. Las combinaciones de personajes son exhaustivas; las secuencias de acciones y tiempos posibles no lo son.

La prueba activa muerte súbita a los **32 segundos** y corta las rondas a los **46 segundos** de simulación si el juego no declara ganador. Es un formato de comparación más corto que una partida normal. Los resultados sin ganador se mantienen como tales. Para comparar esos finales se observa el porcentaje de vida, con una diferencia mínima de 10 puntos porcentuales para señalar ventaja. Esa ventaja no cuenta como victoria.

Resultados globales: **55 por K.O.**, **14 en muerte súbita**, **0 empates** y **57 sin resolver**. Sumaron 70,9 minutos de tiempo simulado. Los bots lanzaron 1364 ataques básicos, 710 especiales y 229 curaciones aceptadas. Emitieron además 757 órdenes de salto, 216 de agacharse y 5093 de sprint; una orden puede no ejecutarse si el perro estaba bloqueado.

## Estadísticas cargadas en Unity

| Perro | Vida | Velocidad base | Sprint | Altura de salto | Resistencia al empuje | Daño básico |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Lola | 110 | 4,8 | 6,08 | 1,11 | 1,1 | 12 |
| Dafne | 90 | 5,2 | 8,6 | 2,35 | 0,85 | 12 |
| Modelo (Glitch) | 100 | 5,2 | 8,6 | 2,35 | 1 | 12 |
| Nordin | 105 | 5,2 | 8,6 | 2,35 | 1,05 | 12 |
| Suneo | 125 | 3,9 | 6,45 | 2,35 | 1 | 13,2 |
| Samuelete | 75 | 4,68 | 7,74 | 2,35 | 1 | 10 |

La resistencia es un multiplicador de la resistencia al empuje del perfil (mayor valor implica menor impulso para el mismo golpe). Las barras del selector son visuales; la tabla recoge los valores efectivos de los prefabs.

## Resultados sin contar los espejos

| Perro | Ganadas | Perdidas | Empates | Sin resolver | Por delante al corte | Por detrás al corte | Curación media (HP) |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Lola | 9 | 7 | 0 | 14 | 1 | 3 | 23,2 |
| Dafne | 7 | 11 | 0 | 12 | 5 | 3 | 20,4 |
| Modelo (Glitch) | 17 | 2 | 0 | 11 | 7 | 0 | 3,3 |
| Nordin | 8 | 7 | 0 | 15 | 1 | 6 | 14,1 |
| Suneo | 8 | 6 | 0 | 16 | 0 | 6 | 20,8 |
| Samuelete | 1 | 17 | 0 | 12 | 5 | 1 | 18,1 |

La curación media incluye duelos donde el perro no llegó a curarse. Un perro con más HP recuperados también puede haber recibido más daño. Este dato sirve para detectar cuánto se usa el recurso, con los resultados y el estado de cada duelo como contexto.

### Por estilo

Cada celda indica **ganadas–perdidas–sin ganador**, excluidos los espejos.

| Perro | Presión | Distancia | Respuesta |
| --- | ---: | ---: | ---: |
| Lola | 4–1–5 | 3–3–4 | 2–3–5 |
| Dafne | 1–4–5 | 5–3–2 | 1–4–5 |
| Modelo (Glitch) | 2–0–8 | 7–2–1 | 8–0–2 |
| Nordin | 2–1–7 | 4–4–2 | 2–2–6 |
| Suneo | 0–0–10 | 4–4–2 | 4–2–4 |
| Samuelete | 0–3–7 | 0–7–3 | 1–7–2 |

### Matriz de los 21 cruces

Lee cada cruce desde el perro de la fila. Fuera de la diagonal se muestra **victorias–derrotas–sin ganador**. En la diagonal se muestra **victorias P1–victorias P2–sin ganador**.

| Perro | Lola | Dafne | Modelo (Glitch) | Nordin | Suneo | Samuelete |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Lola | 1–1–4 | 3–1–2 | 0–4–2 | 1–2–3 | 1–0–5 | 4–0–2 |
| Dafne | 1–3–2 | 1–3–2 | 1–3–2 | 2–1–3 | 0–4–2 | 3–0–3 |
| Modelo (Glitch) | 4–0–2 | 3–1–2 | 3–2–1 | 2–1–3 | 4–0–2 | 4–0–2 |
| Nordin | 2–1–3 | 1–2–3 | 1–2–3 | 2–2–2 | 1–1–4 | 3–1–2 |
| Suneo | 0–1–5 | 4–0–2 | 0–4–2 | 1–1–4 | 0–2–4 | 3–0–3 |
| Samuelete | 0–4–2 | 0–3–3 | 0–4–2 | 1–3–2 | 0–3–3 | 2–0–4 |

### Mordiscos necesarios desde vida completa

Este cálculo usa daño básico, sin habilidades, curación ni caída del escenario. Permite distinguir una diferencia de números base de una ventaja conseguida al ejecutar el kit.

| Ataca | Lola | Dafne | Modelo (Glitch) | Nordin | Suneo | Samuelete |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Lola | 10 | 8 | 9 | 9 | 11 | 7 |
| Dafne | 10 | 8 | 9 | 9 | 11 | 7 |
| Modelo (Glitch) | 10 | 8 | 9 | 9 | 11 | 7 |
| Nordin | 10 | 8 | 9 | 9 | 11 | 7 |
| Suneo | 9 | 7 | 8 | 8 | 10 | 6 |
| Samuelete | 11 | 9 | 10 | 11 | 13 | 8 |

## Lectura por perro y cambios que probaría

**Glitch es el primer candidato a un ajuste.** Acabó 17–2 y quedó por delante en otros 7 duelos sin ganador. Ganó a los cinco rivales en el balance de cada cruce, con 4–0 contra Lola, Suneo y Samuelete. Su especial combina 18 de daño, un radio de 3,1, empuje y 2,5 s de aturdimiento. El área facilita acertar a corta distancia y el aturdimiento recompensa mucho ese acierto. Probaría **2,5 → 1,7 s de aturdimiento**, dejando el daño y el radio iguales en esa primera prueba.

**Samuelete es el primer candidato a una mejora.** Acabó 1–17 y perdió los cinco cruces. Con todo, iba por delante en 5 de sus 12 duelos sin ganador. Lanzó 101 especiales aceptadas en 30 duelos y recuperó 18,1 HP de media. La bomba exige acertar la trayectoria, las quemaduras se refrescan sin acumularse y la bandera requiere defender una zona que el rival puede destruir. Hay margen para sacarle más partido con práctica. Probaría **75 → 80 HP**, conservando velocidad, bombas y curación. El cambio no altera los siete mordiscos de 12 necesarios para tumbarlo, pero sí le permite sobrevivir al sexto mordisco base de Suneo. El objetivo es darle algo más de margen para colocar y defender la bandera.

**Dafne depende de la distancia.** Hizo 5–3 a distancia y 1–4 tanto a presión como a respuesta. Su velocidad y el bajo enfriamiento del proyectil le permiten controlar el espacio, mientras que los 90 HP y su resistencia al empuje de 0,85 penalizan los errores de colocación. La dejaría igual para la siguiente prueba y revisaría en particular el 0–4 contra Suneo.

**Lola cumple como luchadora de presión.** Hizo 9–7 en conjunto y 4–1 presionando. Su salto de 1,11 y su sprint de 6,08 restringen las formas de alcanzar a un rival, y el libro de área y la curación le dan opciones cuando ya está cerca. El registro no justifica subirle la vida ni la velocidad de partida.

**Suneo pega fuerte cuando encuentra su ventana.** Hizo 8–6, incluyendo 4–0 contra Dafne y 0–4 contra Glitch. La mejora lleva cada mordisco de 13,2 a 26,4, pero requiere completar la activación y alcanzar al rival. Sus diez duelos de presión sin espejo quedaron sin resolver. Mantendría velocidad, daño y duración para la siguiente ronda de pruebas.

**Nordin necesita una prueba humana.** Hizo 8–7 y quedó por detrás al corte en 6 duelos. Los bots conocen su posición aunque limiten parte de sus ataques durante el camuflaje. Antes de tocar sus números, probaría si dos jugadores pueden convertir esos cinco segundos de invisibilidad en un buen acercamiento o una retirada.

Probaría primero Glitch y Samuelete, un cambio cada vez, alternando P1 y P2 en Cañón del Desierto y otra arena con el reloj normal. En toda la serie, P1 ganó 29 duelos y P2 ganó 40, por lo que conviene conservar el intercambio de lados en cada prueba. Para Glitch mediría cuántos golpes permite encadenar cada aturdimiento. Para Samuelete registraría los impactos de bomba, los segundos dentro de la cúpula y cuántas banderas logró romper el rival.

## Límites de la prueba

- Son duelos de bots en una sola arena y con un reloj corto. La muestra sirve para priorizar pruebas humanas, no para estimar un porcentaje competitivo real.
- Los bots conocen la posición del rival. Algunos ataques se limitan contra Nordin invisible, pero la sorpresa y la lectura humana de la silueta se representan solo en parte. El alcance real, el empuje y las colisiones sí pasan por Unity.
- Los bots no recorren todas las combinaciones de mando, amagos, ángulos de lanzamiento o pactos de cooperación que puede hacer una persona. Tampoco simulan latencia ni partidas online de tres o cuatro jugadores.
- La consola mostró avisos del sistema de partículas de impacto de los proyectiles de Dafne. El aviso ocurre después de aplicar daño y no interrumpió la serie. Es un problema visual separado del equilibrio.

## Datos

- [Registro de duelos de Unity](duelos-unity.csv)
- [Plantel efectivo](plantel-unity.csv)
- [Resumen calculado](resumen.json)
- [Código de la simulación](simulador-unity.cs.txt)
- [Agregación reproducible](resumir-duelos.cjs)
