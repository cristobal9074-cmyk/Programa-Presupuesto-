# Handoff: Rediseño ejecutivo — Qubi Cost Electrical (WPF)

## Overview
Rediseño visual completo del shell y las pantallas principales de **Qubi Cost Electrical** (app WPF de presupuestos eléctricos) hacia una estética profesional/ejecutiva, manteniendo la **barra de navegación arriba** (sin sidebar). No cambia funcionalidad ni arquitectura: solo la capa visual (`src/QubiCostElectrical.Wpf/DesignSystem/` y las vistas XAML).

## Sobre los archivos de diseño
`Qubi Cost Ejecutivo.dc.html` es una **referencia de diseño hecha en HTML** — un prototipo navegable que muestra la apariencia e interacción esperadas. **No es código para copiar.** La tarea es recrear este diseño en el codebase WPF existente, usando sus patrones actuales: recursos en `DesignSystem/*.xaml` (Colors, Typography, Buttons, Cards, DataGrid), `ShellWindow.xaml` para el chrome, y las vistas en `Features/{Modulo}/`.

## Fidelidad
**Alta fidelidad (hifi).** Colores, tipografía, espaciados y jerarquías son finales. Recrear con precisión usando `DynamicResource` sobre el design system existente (actualizar los valores de `Colors.xaml`, no hardcodear).

## Sistema visual (design tokens)
- **Chrome superior (barra de título + nav):** gradiente `#101C30 → #0C1626`. Texto principal `#F4F7FB`, secundario `#9DB1C9`, apagado `#67788E`, separadores `rgba(255,255,255,0.09–0.14)`.
- **Acento:** `#2563B0` (botón primario, tab activo con subrayado interior de 2px, links).
- **Contenido:** fondo canvas `#EEF1F5`, tarjetas `#FFFFFF` con borde `#DDE3EA` y radio `14px`; cabeceras de tabla fondo `#FAFBFD`; filas separadas por `#EEF2F6`, hover `#F6F9FC`.
- **Tinta:** títulos `#101A26`/`#17202B`, cuerpo `#3C4A5C`, secundario `#5C6A7C`, muted `#7B8798`, deshabilitado `#94A1B0`.
- **Semánticos:** éxito `#1E7A4B` (fondo `#E3F3EA`), alerta `#C98A1B`/`#9A6A10` (fondo `#FBF1DD`), peligro `#B23434`/`#D64545` (fondo `#FDECEC`), info `#2B5AA0` (fondo `#E8EFFA`), morado MO `#6B4FA8` (fondo `#EFEAFA`).
- **Tipografía:** IBM Plex Sans (UI) + IBM Plex Mono (todas las cifras, códigos y montos — siempre alineados a la derecha). En WPF: empaquetar las fuentes o sustituir por Segoe UI + Consolas manteniendo la regla mono-para-cifras. Escala: labels 10px bold letter-spacing 1–1.6px MAYÚSCULAS; cuerpo 12px; títulos de página 16px/700; KPI 24px mono/600.
- **Radios:** tarjetas 14px, botones/inputs 8–9px, chips 6px, dropdowns 12px.

## Estructura del shell (de arriba hacia abajo)
1. **Barra de título (58px, chrome oscuro):** logo Q (34px, radio 8, fondo acento) + wordmark QUBI COST / ELECTRICAL; selector de proyecto activo (pill translúcida `rgba(255,255,255,0.06)`, borde `0.14`, label "PROYECTO ACTIVO" 9px + nombre 12px/600); buscador global (fondo `rgba(0,0,0,0.28)`, placeholder + kbd `Ctrl+K`); a la derecha: indicador de guardado (punto verde `#46C07A` + "Guardado HH:MM"), botón Guardar (secundario translúcido), botón **Revisar** (primario acento con badge rojo de alertas), avatar iniciales (fondo `#2E4468`).
2. **Nav principal (44px, mismo chrome, separada por línea `rgba(255,255,255,0.09)`):** tabs directas `Resumen · Itemizado · Cubicación · Cubic. SC · APU · Plantillas` y grupos dropdown `Proyecto ▾ · Precios y compras ▾ · Cierre y oferta ▾`. Tab activa: fondo `rgba(255,255,255,0.14)`, texto blanco, `inset 0 -2px 0 <acento>`. Inactiva: texto `#9DB1C9`, hover fondo `0.09`. Dropdown: panel blanco radio 12, sombra `0 18px 40px rgba(9,20,38,0.22)`, encabezado de sección 9px bold tracking 1.4, ítems con título 12px/600 + subtítulo 10px muted, **anclado al botón** (position relative), se cierra al clic fuera.
3. **Barra de contexto (blanca, borde inferior `#DDE3EA`):** breadcrumb `Grupo / Proyecto` 10px + título de página 16px/700 a la izquierda; chips a la derecha (`Estado`, `Versión`, `Moneda CLP · UF`) fondo `#F1F4F8` borde `#DDE3EA` radio 6.
4. **Contenido** con padding 24px, contenedores max-width 900–1240px centrados.
5. **Barra de estado (blanca, borde superior):** atajos de teclado a la izquierda, sync del banco de precios + usuario/rol a la derecha, 10px muted.

## Pantallas (16 rutas, todas maquetadas en el prototipo)
- **Resumen ejecutivo:** 4 KPI cards (COSTO DIRECTO / GASTOS GENERALES / UTILIDAD / TOTAL OFERTA NETO — valor 24px mono + delta coloreado); grid `1fr 340px`: tabla "Partidas principales" (ítem, partida, barra de avance 56×4px coloreada por estado, costo directo, % total) + columna lateral con "Avance del flujo" (7 pasos: check verde completado, paso actual relleno acento, futuros gris) y "Alertas de revisión" (punto de color + título + detalle).
- **Itemizado:** toolbar (+ Nueva partida primario, Importar Excel, Pegar desde portapapeles, contador de filas); tabla jerárquica: capítulos en fila destacada `#F4F7FB` bold, sub-partidas indentadas 14px; columnas ÍTEM/DESCRIPCIÓN/UD/CANTIDAD/P.UNITARIO/TOTAL.
- **Cubicación:** toolbar con barra de fórmula estilo Excel (`fx = LARGO × ALTO × N…` en mono sobre fondo `#F1F4F8`); tabla con sectores como filas de grupo; footer de total alineado a la derecha en `#FAFBFD`.
- **Cubicación SC:** tabla comparativa conjunto vs itemizado con columna DIFERENCIA coloreada y chip de estado Coincide/Difiere.
- **APU:** layout maestro-detalle `320px + 1fr`; lista de partidas con punto de estado (verde=completo, acento=editando, ámbar=sin APU) y fila activa `#EEF3FA`; detalle con chips de tipo de recurso (MAT azul / MO morado / EQ ámbar), columnas recurso/ud/cant/PU/subtotal y footer "Precio unitario resultante".
- **Banco de precios:** buscador local + tabla con chip de vigencia (Vigente verde / Vence N d ámbar / Vencido rojo).
- **Cotizaciones:** comparativo por proveedor en columnas; mejor precio en verde + chip "mejor oferta".
- **Lista de compra:** consolidado con footer de total.
- **Datos del proyecto:** dos columnas de tarjetas-formulario (campos label 10px + caja `#FBFCFE` borde `#D3DBE4`) + tarjeta "Parámetros comerciales" (GG/UTILIDAD/IVA en 18px mono).
- **Antecedentes y planos:** tabla de documentos con chips de tipo coloreados.
- **Monedas e indicadores:** 3 cards (UF/USD/EUR) + tabla de materiales en moneda extranjera con equivalencia CLP.
- **Revisión final:** lista de tarjetas checklist (círculo `!` rojo/ámbar o `✓` verde + acción secundaria) y CTA final "Generar oferta y exportar →".
- **Versiones:** historial con badge de revisión cuadrado (Rev. actual en acento), total mono y delta coloreado, botón Comparar.
- **Órdenes de cambio:** tabla con impacto +/− coloreado (rojo aumenta, verde reduce) y chip de estado; impacto neto acumulado en la toolbar.
- **Oferta y exportación:** 3 cards PDF/XLS/DOC + banner de precios congelados con TOTAL OFERTA 22px mono y CTA primario.

## Interacciones
- Navegación entre rutas mantiene el mapping actual de `ShellRoute` / `ShellRouteCatalog` (los 16 títulos y grupos coinciden 1:1 con `ShellRoute.cs`).
- Dropdowns de grupo: clic abre/cierra, clic en ítem navega y cierra, clic fuera cierra.
- Hover en filas de tabla `#F6F9FC`; botones secundarios hover `#F3F6FA`; primario `brightness(1.12)`.
- Botón "Revisar" navega a Revisión final; badge = número de alertas.
- Mantener stepper/contexto (`ShowContextBar`, chips de Estado/Versión) del `ShellViewModel` actual.

## Mapeo al codebase
- Chrome y nav: `Shell/ShellWindow.xaml`, `Shell/NavDropdownGroup.xaml`, `Shell/ShellWorkflowStepper.xaml`.
- Tokens: `DesignSystem/Colors.xaml` (+ `Colors.Dark.xaml`), `Typography.xaml`, `Buttons.xaml`, `Cards.xaml`, `DataGrid.xaml`, `Spacing.xaml`.
- Pantallas: `Features/Dashboard|Itemizado|Cubicacion|CubicacionSc|Apu|Templates|Prices|Quotes|Purchases|Review|Versions|ChangeOrders|Export|Project|Documents|Currency`.
- No tocar Domain/Application; el rediseño es solo capa WPF.

## Archivos incluidos
- `Qubi Cost Ejecutivo.dc.html` — prototipo navegable (abrir en navegador; las 16 rutas funcionan desde la nav superior).
- `screenshots/` — captura PNG de cada una de las 16 pantallas, nombradas por ruta.
