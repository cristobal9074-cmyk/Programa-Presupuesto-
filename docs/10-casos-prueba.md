# Casos de prueba

## Objetivo

Esta lista define pruebas minimas para evitar romper calculos, persistencia, UI critica y exportacion.

## Pruebas existentes

La solucion contiene pruebas en:

- `PresupuestoElectrico.Tests/Application/BudgetCalculationServiceTests.cs`
- `PresupuestoElectrico.Tests/Application/EstadoPagoServiceTests.cs`
- `PresupuestoElectrico.Tests/Application/ValidationServiceTests.cs`
- `PresupuestoElectrico.Tests/Domain/ApuEngineTests.cs`
- `PresupuestoElectrico.Tests/Domain/BudgetEngineTests.cs`

Comando:

```powershell
dotnet test PresupuestoElectrico.sln --no-build
```

## Pruebas manuales obligatorias despues de cambios UI

1. Abrir la aplicacion.
2. Crear proyecto.
3. Editar datos del proyecto.
4. Guardar.
5. Cerrar y abrir proyecto.
6. Entrar a Itemizado.
7. Entrar a Cubicacion.
8. Agregar material.
9. Cambiar cantidad.
10. Ver totales.
11. Entrar a APU.
12. Cambiar de partida sin parpadeo visible.
13. Entrar a C.SEC y crear tablero/circuito.
14. Enviar C.SEC a presupuesto.
15. Ejecutar revision final.
16. Exportar Excel.

## Casos de calculo

- Cubicacion con material y mano de obra.
- Cantidad cero genera advertencia.
- Cantidad negativa se permite como ajuste.
- Material sin precio genera advertencia.
- Precio negativo genera error.
- GG y utilidad no pueden ser negativos.
- CLP/USD requieren UF valida.
- USD requiere tipo de cambio valido.

## Casos APU

- APU sin recursos genera error.
- Recurso con rendimiento cero genera error.
- Recurso sin unidad genera advertencia.
- Merma afecta materiales.
- Herramientas se calculan sobre MO/HH si no hay recurso explicito.
- Transporte se calcula si no hay recurso TR explicito.
- Total partida = precio unitario * cantidad partida.

## Casos SQLite

- Guardar snapshot completo.
- Guardado incremental de `cubicacion`.
- Guardado incremental de `apu`.
- Cargar proyecto guardado.
- Migrar base antigua.
- Validar `PRAGMA quick_check`.
- No perder JSON de propiedades nuevas.

## Casos exportacion

- Excel contiene hojas esperadas.
- Totales coinciden con `BudgetEngine`.
- Moneda coincide con configuracion del proyecto.
- Oferta cliente no muestra datos internos.
- Revision final aparece en hoja interna.

## Casos rendimiento

- Catalogo de materiales grande busca sin congelar UI.
- Cubicacion con muchas filas no pierde seleccion.
- Cambio de partida no debe mostrar pantalla en blanco.
- C.SEC con muchos circuitos no debe recalcular visualmente todo si no es necesario.

