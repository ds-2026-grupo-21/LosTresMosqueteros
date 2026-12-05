# Flujo de contribución

## Ramas
- `main`: integración principal y estable; desde el TP03 sólo debe recibir cambios que compilen y superen las pruebas definidas.
- `stg`: versión candidata a prueba.
- `prod`: versión aprobada para entrega o defensa.
- `feature/configuracion-inicial`: rama especial utilizada exclusivamente en el TP02.
- `feature/<numero-issue>-<descripcion-corta>`: convención para las capacidades posteriores al TP02.

## Flujo
1. Crear un issue por tarea en el Project. Asignar una persona responsable, describir el resultado esperado, asociar el RF cuando corresponda y registrar la estimación. Al cierre, actualizar estado y horas reales.
2. Actualizar `main` y crear la rama `feature/<numero-issue>-<descripcion>`.
3. Realizar commits identificables por integrante y vincularlos con el issue.
4. Abrir el PR contra `main`, completar la plantilla y vincular el issue. Otra persona del grupo debe revisar y aprobar. Integrar cuando los jobs `backend` y `frontend` estén en verde.
5. Para el trabajo final, verificar la aprobación de los TP de cursada y abrir **un PR de `main` hacia `prod`**. Incluir instrucciones, resultados y documentación. Solicitar revisión a `@ds-2026-grupo-21/reviewers` y avisar a la cátedra por correo o Slack con la URL hasta el **11/12/2026 inclusive**.
6. Resolver las observaciones mediante PR internos hacia `main` y volver a solicitar revisión sobre el mismo PR final. El merge a `prod` requiere aprobación docente y los checks correspondientes. Acordar la defensa una vez aprobado el PR y realizarla antes del **18/12/2026**.

## URL para crear un PR de funcionalidad
`https://github.com/ds-2026-grupo-21/LosTresMosqueteros/compare/main...feature/<numero-issue>-<descripcion-corta>?expand=1`
