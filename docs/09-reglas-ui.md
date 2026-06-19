# Reglas UI

## Objetivo

La interfaz debe sentirse como una aplicacion profesional de escritorio: rapida, densa pero legible, estable y coherente entre modulos.

## Principios visuales

- Usar jerarquia clara: titulo, acciones, filtros, tabla, resumen y estado.
- Evitar textos cortados.
- Evitar controles superpuestos.
- Evitar botones que parezcan campos de texto.
- Evitar exceso de colores. Azul corporativo para accion principal; verde solo para correcto; rojo/ambar para alertas.
- Usar espacios compactos y consistentes.
- Mantener informacion importante visible sin scroll innecesario.

## Grillas

- Encabezados claros y cortos.
- Columnas con ancho fijo o proporcional segun uso.
- No mostrar demasiadas columnas si existe panel de detalle.
- Las columnas calculadas deben ser de solo lectura y tener color suave.
- Las celdas editables deben parecer editables.
- Navegacion por teclado debe ser prioritaria.
- Evitar refrescar toda la grilla al cambiar una celda.

## Navegacion

- Las pestañas principales deben ser predecibles:
  - Proyecto.
  - Itemizado.
  - Cubicacion.
  - C.SEC.
  - APU.
  - Materiales.
  - Revision.
  - Resumen.
  - Exportar.
  - Config.
- Cambiar de pestaña no debe provocar parpadeo visible.
- Conservar seleccion cuando sea posible.
- Las nuevas pantallas deben registrarse en `WorkspacePageFactory` (`MainForm.WorkspaceNavigation.cs`) como `*WorkspacePage`, no agregarse como otro `switch` dentro de `MainForm`.
- `MainForm` debe actuar como shell: guardar estado visual, preparar workspace, actualizar header/status y delegar el render a `PageNavigator`.

## Arquitectura UI

Estructura vigente:

- `Shell`: contenedor, navegación, status bar y layout global (`ShellCompositionService`, `ShellLayoutBuilder`).
- `Navigation`: `PageNavigator` + `WorkspacePageFactory` + `IWorkspacePage`.
- `Pages`: `*WorkspacePage` por módulo, con deps inyectadas vía `*PageHost` en `MainForm`.
- `Presenters`: preparan estado y casos de uso para la UI.
- `ViewModels`: datos listos para mostrar.
- `Controls`: componentes reutilizables (`AppStatusBar`, `AppToastHost`, etc.).

Flujo de navegación:

1. `AppNavigationBar` / atajos → `MainFormNavigationService.Navigate`.
2. `ShellNavigation.RenderPage` → `TryRenderWorkspacePage`.
3. `PageNavigator` crea la página desde `WorkspacePageFactory`, monta `View` en `workspace` y ejecuta `OnNavigatedTo` / `OnNavigatedFrom`.

Notificaciones: `AppToast` / `AppToastHost` (registrado en `ShellCompositionService`). No usar stubs paralelos.

## Acciones

- `Guardar` y `Abrir` deben estar arriba.
- Acciones destructivas deben pedir confirmacion.
- Acciones frecuentes visibles; acciones secundarias en menu.
- Los botones deben usar verbos claros: Agregar, Duplicar, Quitar, Validar, Exportar.

## Estados

- Mostrar estado del proyecto y guardado.
- Mostrar alertas numericas sin invadir la pantalla.
- Mostrar errores con mensaje accionable.
- No ocultar fallas tecnicas: reportarlas con contexto.

## Rendimiento visual

- Usar doble buffer en grillas/paneles con repintado frecuente.
- Suspender layout durante cambios masivos.
- Usar debounce para busquedas y resumenes costosos.
- Evitar reconstruir controles completos cuando solo cambia un valor.

## Regla general

Si una pantalla parece una planilla Excel pegada, revisar si corresponde:

- panel de contexto;
- tabla principal limpia;
- panel de detalle;
- resumen ejecutivo;
- acciones rapidas por lote.
