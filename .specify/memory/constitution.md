<!--
Sync Impact Report
==================
Version change: (plantilla sin completar) → 1.0.0
Bump rationale: ratificación inicial; se reemplazan todos los placeholders de la
plantilla por principios concretos del proyecto.

Principios definidos (todos nuevos):
- [PRINCIPLE_1_NAME] → I. Privacidad y aislamiento por usuario (NO NEGOCIABLE)
- [PRINCIPLE_2_NAME] → II. Registro sin fricción, consulta y categorización a cargo del usuario
- [PRINCIPLE_3_NAME] → III. El PRD define el alcance (NO NEGOCIABLE)
- [PRINCIPLE_4_NAME] → IV. Secretos fuera del repositorio
- [PRINCIPLE_5_NAME] → V. Integridad de importes y monedas

Secciones agregadas:
- [SECTION_2_NAME] → Restricciones Técnicas y de Seguridad
- [SECTION_3_NAME] → Flujo de Desarrollo y Puertas de Calidad

Secciones removidas: ninguna.

Plantillas y artefactos revisados:
- ✅ .specify/templates/plan-template.md — "Constitution Check" es genérico
  ("Gates determined based on constitution file"); no requiere cambios.
- ✅ .specify/templates/spec-template.md — las secciones obligatorias
  (User Scenarios, Requirements, Success Criteria, Assumptions) alcanzan para
  expresar los principios; no requiere cambios.
- ✅ .specify/templates/tasks-template.md — la estructura por user story y la
  fase de Polish admiten las tareas derivadas de principios; no requiere cambios.
- ✅ .claude/skills/speckit-*/SKILL.md — usan rutas genéricas
  (`.specify/memory/constitution.md`); sin referencias desactualizadas a agentes.
- ✅ AGENTS.md / CLAUDE.md — alineados; ver nota sobre secretos en el Principio IV.

TODOs diferidos: ninguno.
-->

# Gestión de Gastos Constitution

## Core Principles

### I. Privacidad y aislamiento por usuario (NO NEGOCIABLE)

Los datos de la aplicación son las finanzas personales de una persona. Cada cuenta es
individual y privada.

- Toda consulta, cálculo o mutación de movimientos y categorías DEBE filtrar por el
  usuario de la sesión activa; nunca se confía en un identificador de propietario que
  venga del cliente.
- Intentar leer, modificar o eliminar un recurso ajeno indicando su identificador
  directamente DEBE devolver una negativa y dejar el recurso sin cambios.
- Toda pantalla y toda acción DEBEN exigir sesión autenticada.
- Ninguna funcionalidad puede exponer datos de un usuario a otro, ni siquiera de forma
  agregada o anonimizada.

Cada feature que toque datos de usuario DEBE incluir al menos un test que verifique el
aislamiento entre dos usuarios distintos (referencia: RF-03, RF-04, AC-05 a AC-08).

**Rationale**: es el único requisito cuya violación es irreversible para el usuario. Un
bug de aislamiento filtra información financiera privada, y no se detecta probando con
una sola cuenta.

### II. Registro sin fricción, consulta y categorización a cargo del usuario

El valor de la app es que registrar un movimiento cueste segundos y que después se pueda
responder "en qué se me va la plata".

- Registrar un gasto o ingreso DEBE requerir únicamente monto, moneda, categoría y fecha;
  fecha y moneda DEBEN venir con valor por defecto. Ningún campo libre puede ser
  obligatorio.
- El usuario DEBE poder consultar sus movimientos individuales con filtros de fecha,
  categoría y moneda, cada uno con un valor por defecto explícito.
- El usuario DEBE poder personalizar su categorización: crear categorías propias,
  renombrarlas y darlas de baja lógicamente, conservando el nombre en los movimientos ya
  registrados.
- Agregar un campo obligatorio al formulario de registro o un paso extra al camino de
  carga rápida DEBE justificarse en el plan como excepción.

**Rationale**: la fricción de carga es el problema que la app existe para resolver. Cada
campo obligatorio nuevo es una razón más para que el usuario deje de registrar.

### III. El PRD define el alcance (NO NEGOCIABLE)

`PRD.md` es la fuente de verdad de qué se construye.

- Toda feature implementada DEBE trazar a un RF del PRD, y todo criterio de aceptación
  verificado DEBE trazar a un AC.
- NO se agrega funcionalidad que no esté en el PRD, por conveniente que parezca. La
  sección "Fuera de Alcance" es vinculante, no orientativa.
- Si una necesidad real no está cubierta, el camino es enmendar el PRD primero (nuevo RF
  y AC, numerados al final) y recién después implementar.
- Las spec, plan y tasks de cada feature DEBEN citar los RF/AC que cubren.

**Rationale**: el alcance acotado es lo que hace entregable este proyecto. Las features
"gratis" traen esquema, UI, tests y mantenimiento que nadie pidió.

### IV. Secretos fuera del repositorio

Ninguna credencial vive en el código ni en el control de versiones.

- Las cadenas de conexión, contraseñas y claves DEBEN leerse de variables de entorno (o
  de user-secrets en desarrollo local, que es el mecanismo equivalente fuera del repo).
- Está PROHIBIDO commitear credenciales en `appsettings*.json`, en los `.sql` de
  `backend/db/` o en cualquier archivo versionado. Los archivos de ejemplo
  (`appsettings.Development.example.json`) llevan placeholders, nunca valores reales.
- Las contraseñas de usuario DEBEN almacenarse con hash seguro (bcrypt o argon2), nunca
  en texto plano ni con cifrado reversible (RNF-03).
- Un secreto que llegó a un commit se considera comprometido: se rota, no se borra del
  diff y listo.

**Rationale**: un secreto versionado sigue en el historial de Git para siempre, y este
repositorio es público.

### V. Integridad de importes y monedas

Los números que muestra la app son su producto; un total mal calculado la vuelve inútil.

- Todo total, subtotal y balance DEBE sumar únicamente montos de una misma moneda. No hay
  conversión, ni cotización, ni total consolidado (RF-29).
- Los montos DEBEN validarse como número mayor a cero con la cantidad de decimales que
  define su moneda, y persistirse en un tipo decimal exacto — nunca en punto flotante.
- La cantidad de decimales y el conjunto de monedas son datos, no constantes del código:
  sumar una moneda al catálogo NO DEBE requerir cambios de código (RF-32).
- Los totales del dashboard DEBEN agregarse en la consulta a la base de datos, no en el
  frontend.

**Rationale**: mezclar monedas produce un número que parece correcto y no significa nada;
calcular totales en el cliente rompe el objetivo de rendimiento con 10000 movimientos.

## Restricciones Técnicas y de Seguridad

- **Stack fijo**: backend .NET 10 (`net10.0`) con EF Core 9.x + Pomelo.MySQL; frontend
  React 19 + Vite sobre Node 24 con pnpm; base MySQL 8.4.5, schema `gestiongastos`.
  EF Core permanece en 9.x a propósito hasta que Pomelo publique provider para EF Core 10.
- **Cambios de stack**: incorporar un framework, ORM o librería de infraestructura nueva
  DEBE justificarse en la tabla de Complexity Tracking del plan.
- **Sesión**: DEBE expirar tras 24 h de inactividad (RNF-04).
- **Rendimiento**: dashboard < 2 s p95 con 1000 movimientos y < 4 s p95 con 10000
  (RNF-01); confirmación de guardado < 1 s p95 (RNF-02). Toda feature que agregue
  consultas al dashboard DEBE evaluarse contra estos límites.
- **Entorno de ejecución**: los comandos se corren desde Windows (PowerShell), no desde
  WSL. Un `pnpm install` hecho desde WSL genera symlinks que `node.exe` no resuelve.
- **Smoke checks**: `/health` (no toca la base) y `/health/db` DEBEN seguir funcionando.

## Flujo de Desarrollo y Puertas de Calidad

- **Especificación primero**: el trabajo pasa por spec → plan → tasks → implement. La
  spec de una feature DEBE citar los RF y AC del PRD que cubre.
- **Puerta de constitución**: el plan DEBE completar el Constitution Check antes de la
  fase de investigación y volver a evaluarlo después del diseño. Toda violación va a
  Complexity Tracking con su alternativa más simple rechazada y el porqué.
- **Tests**: los AC del PRD son la definición de "hecho". Backend con xUnit, frontend con
  Vitest. Toda feature que toque datos de usuario lleva su test de aislamiento
  (Principio I); toda feature que toque importes lleva su test con dos monedas
  (Principio V).
- **Verde antes de mergear**: `dotnet test` y `pnpm test` DEBEN pasar.
- **Revisión**: toda revisión verifica el cumplimiento de estos principios, no solo la
  corrección del código.

## Governance

Esta constitución tiene precedencia sobre cualquier otra práctica del proyecto. Ante un
conflicto entre esta constitución y `AGENTS.md`, una spec, un plan o la costumbre, manda
la constitución.

- **Enmiendas**: se proponen editando este archivo, con justificación explícita del
  cambio y de su impacto en las plantillas de `.specify/templates/`. Una enmienda no está
  completa hasta que los artefactos dependientes quedan sincronizados.
- **Versionado semántico**:
  - MAJOR: se elimina o redefine un principio de forma incompatible con lo anterior.
  - MINOR: se agrega un principio o una sección, o se amplía materialmente una guía.
  - PATCH: aclaraciones, correcciones de redacción y refinamientos no semánticos.
- **Cumplimiento**: los principios marcados NO NEGOCIABLE (I y III) no admiten excepción
  vía Complexity Tracking; requieren enmienda de esta constitución o del PRD. El resto
  admite excepción documentada y justificada en el plan de la feature.
- **Guía operativa**: `AGENTS.md` (referenciado por `CLAUDE.md`) mantiene el detalle de
  cómo correr, configurar y no romper el proyecto. Es subordinado a este documento.

**Version**: 1.0.0 | **Ratified**: 2026-08-14 | **Last Amended**: 2026-08-14
