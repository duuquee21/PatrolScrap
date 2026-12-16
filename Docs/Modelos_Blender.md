# Modelos de Blender para los sitios de interés

Ocho modelos low-poly para los personajes, animales y lugares del desierto. Cada uno se hace con un script de Python que escribe una IA de texto (Claude, ChatGPT...). No sirven los generadores 3D que sacan una sola malla: el juego anima las piezas por su nombre, así que tienen que venir separadas.

Mientras falte un modelo, el juego usa uno provisional hecho con bloques.

## Pasos

1. Pega en la IA el **bloque común** y debajo **una sola ficha**.
2. En Blender 5.1, archivo nuevo > pestaña **Scripting** > **New**. Pega el script.
3. Arriba del script, cambia `CARPETA_SALIDA` por la ruta de la carpeta `Assets/Arte` del proyecto. Pulsa **Run Script** (Alt+P).
4. Gira una pierna o un ala con **R**: debe girar desde la articulación. Si algo está mal, dile a la IA qué pieza y qué falla.
5. Guarda también el `.blend`, fuera de `Assets`.
6. En Unity, con la escena de conducción abierta: **PatrolScrap > Configurar sitios de interés**. Mira el informe de la consola, que avisa si falta una pieza o un material, y guarda la escena con Ctrl+S.

El paso 6 se puede repetir con cada modelo nuevo. Si vuelves a exportar un modelo con el mismo nombre, repítelo también.

| Orden | Archivo | Estado |
|---|---|---|
| 1 | `Persona.fbx` | Hecho |
| 2 | `CocheAveriado.fbx` | Pendiente |
| 3 | `Camello.fbx` | Pendiente |
| 4 | `Buitre.fbx` | Pendiente |
| 5 | `Cofre.fbx` | Pendiente |
| 6 | `Hito_Esqueleto.fbx` | Pendiente |
| 7 | `Hito_Avioneta.fbx` | Pendiente |
| 8 | `Hito_Arco.fbx` | Pendiente |

El pozo, el obelisco y la cabeza de piedra no hay que modelarlos: salen del arte que ya está en el proyecto.

## Bloque común

```
Escribe un script de Python completo para Blender 5.1 (bpy) que modele el objeto de la FICHA
y lo exporte a FBX para Unity. Devuélveme solo el script, sin partes por rellenar.

ESTILO: low-poly facetado, sombreado plano, sin texturas. Es un juego de desierto visto desde
una cámara a 40 metros: silueta muy clara, formas gruesas y algo exageradas, sin detalles de
menos de 5 cm. Que no parezca un montón de cubos: usa bmesh, biseles, conicidad y secciones
que cambien de tamaño.

REGLAS:
- Empieza borrando todo lo que haya en la escena. Unidades en metros, escala 1.
- El frente mira hacia -Y, arriba es +Z. Apoyado en Z=0 y centrado en X=0, Y=0.
- Un Empty raíz en (0,0,0) con el nombre de la ficha. Todas las piezas cuelgan de él,
  directamente o a través de otra pieza, con los nombres EXACTOS de la ficha.
- El origen de cada pieza móvil está en su articulación (hombro, cadera, eje de rueda).
- Rotación 0 y escala 1 en todos los objetos. Al emparentar, conserva la posición en el mundo.
- Las piezas móviles se meten un poco en el cuerpo, para que no se vea hueco al girar.
- _I es la izquierda del modelo (+X) y _D la derecha (-X).
- Sin armature, animaciones, cámaras, luces ni modificadores sin aplicar.
- Normales hacia fuera, mallas cerradas, sin caras duplicadas.
- Materiales Principled BSDF de color liso, con los nombres EXACTOS de la ficha.
- Usa solo bpy, bmesh, math, mathutils, os y random con semilla fija.
- Prefiere bpy.data y bmesh a bpy.ops, para que no dependa de la selección.

EXPORTAR: define arriba CARPETA_SALIDA = "" y, si está vacía, avisa y no exportes.
Usa bpy.ops.export_scene.fbx con object_types={'EMPTY','MESH'}, axis_forward='-Z', axis_up='Y',
apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE', bake_anim=False,
add_leaf_bones=False. El archivo se llama como la raíz.
Al final imprime por cada pieza: nombre, medidas, origen y triángulos, y el total.

FICHA:
```

## Fichas

### 1. Persona

```
Raíz: Persona. Viajero del desierto, 1,75 m, máximo 1200 triángulos. Cabeza y manos algo grandes.
De pie, brazos caídos y piernas rectas.
Piezas: Cuerpo (torso y cadera, con túnica corta y cinturón), Cabeza (hija de Cuerpo, origen en
el cuello, con nariz y ojos simples), Brazo_I y Brazo_D (hijos de Cuerpo, origen en el hombro),
Pierna_I y Pierna_D (origen en la cadera, con bota), Mochila (hija de Cuerpo).
Tres gorros hijos de Cabeza, colocados los tres en su sitio aunque se solapen; el juego enseña
solo uno: Gorro_Sombrero (ala ancha), Gorro_Turbante, Gorro_Gorra.
Materiales: PS_Piel (#B5794F), PS_Tela (#CFC4AD), PS_Cuero (#9C7C65), PS_Pintura_Roja (#D36F59,
solo pañuelo y gorra), PS_Goma (#4B4B50, ojos y suelas).
```

### 2. Coche averiado

```
Raíz: CocheAveriado. Utilitario antiguo y simpático, cuadrado con cantos redondeados, 3,4 m de
largo, 1,7 de ancho y 1,5 de alto, máximo 2500 triángulos. Entero y sin óxido: el juego lo
ensucia, le abre el capó y le quita una rueda por código.
Piezas: Carroceria (con pasos de rueda huecos, ventanas, faros, parachoques y motor visible bajo
el capó), Capo (origen en la bisagra, junto al parabrisas), Maletero (origen en su bisagra),
Rueda_DI, Rueda_DD, Rueda_TI, Rueda_TD (delantera/trasera, izquierda/derecha; origen en el centro
de la rueda), Gancho (argolla en el parachoques delantero, origen en la argolla).
Materiales: PS_Pintura_Averiado (#4FA3A0), PS_Pintura_Blanca (#EAE7DF, techo), PS_Ventana
(#59696F), PS_Goma (#4B4B50), PS_Acero (#CED1D6), PS_Hierro (#95979C, motor), PS_Cristal (#CBE7ED, faros).
```

### 3. Camello

```
Raíz: Camello. Dromedario de una joroba, 2,3 m de alto hasta la cabeza y 2,8 de largo, máximo
1500 triángulos. Joroba, cuello curvo y patas largas muy marcados.
Piezas: Cuerpo (tronco y joroba), Cuello (origen en la base), Cabeza (hija de Cuello, origen en
la nuca, con morro y orejas), Cola (origen en la base), Pata_DI, Pata_DD, Pata_TI, Pata_TD
(delantera/trasera, izquierda/derecha; origen en la cadera u hombro), y en cada una su parte
baja Bajo_DI, Bajo_DD, Bajo_TI, Bajo_TD (hija de su pata, origen en la rodilla, con la pezuña).
Además Montura (hija de Cuerpo): manta con alforjas, pieza aparte para poder ocultarla.
Materiales: PS_Pelo_Camello (#C79A62), PS_Pelo_Oscuro (#7A5634, joroba, cola y pezuñas), PS_Tela
(#CFC4AD), PS_Pintura_Roja (#D36F59, manta), PS_Goma (#4B4B50, ojos).
```

### 4. Buitre

```
Raíz: Buitre. Alas abiertas en horizontal, 2,6 m de envergadura y 1 m de largo, máximo 600
triángulos. Se ve desde arriba y de lejos: alas anchas con 4 o 5 plumas separadas en la punta.
Piezas: Cuerpo (con collar de plumas claro), Cabeza (hija de Cuerpo, origen en el cuello, pelada
y con pico curvo), Ala_I y Ala_D (origen en el hombro), PuntaAla_I y PuntaAla_D (hijas de su ala,
origen en el codo), Cola (abanico, origen en la base), Patas.
Excepción: el centro del cuerpo está en (0,0,0), no apoyado en el suelo.
Materiales: PS_Pluma_Oscura (#4A3B33), PS_Hueso (#F1ECDF, collar), PS_Piel (#B5794F, cabeza),
PS_Pintura_Amarilla (#EDD361, pico y patas).
```

### 5. Cofre

```
Raíz: Cofre. Cofre del tesoro robusto, 1,4 m de ancho, 0,9 de fondo y 1 de alto, tapa curva,
máximo 900 triángulos.
Piezas: Base (hueca de verdad, con tablas y herrajes), Tapa (origen en la bisagra trasera, hueca),
Oro (montón de monedas y lingotes que asoma al abrir), Cerradura (hija de Tapa).
Además MarcaX, hija de la raíz: una X plana en el suelo de 3 m, dos tablones viejos cruzados.
Materiales: PS_Madera_Seca (#BCA486), PS_Hierro (#95979C), PS_Oro (#F9DF89), PS_Pintura_Roja
(#D36F59, MarcaX).
```

### 6. Esqueleto gigante

```
Raíz: Hito_Esqueleto. Esqueleto de una bestia enorme medio enterrada, 22 m de largo, 11 de ancho y
8 de alto, máximo 3500 triángulos. Un coche de 1,5 m de ancho tiene que poder pasar por dentro a
lo largo, entre las costillas: pasillo libre de 6 m de ancho y 5 de alto, sin nada en el suelo.
Piezas: Craneo (apartado a un lado de la salida, con cuernos y mandíbula, 5 m), Costillas (7 pares
curvados de distinto tamaño, uno de ellos roto), Columna (vértebras en lo alto), Cola (vértebras que
se hunden en la arena). Todo lo que toca el suelo baja hasta Z=-1.
Materiales: PS_Hueso (#F1ECDF), PS_Hueso_Viejo (#C9B994).
```

### 7. Avioneta estrellada

```
Raíz: Hito_Avioneta. Avioneta de carga bimotor estrellada hace años, unos 16 m de largo y 5 de
alto, máximo 3500 triángulos. Morro clavado en la arena y cola levantada.
Piezas: Fuselaje (con un agujero grande en el costado y costillas metálicas a la vista), AlaPuesta,
AlaRota (arrancada, en el suelo a 4 m), Cola, Motor (suelto, con hélice doblada), Cajas (3 cajas
desparramadas). Lo que toca el suelo baja hasta Z=-1.
Materiales: PS_Aluminio (#E5E7EA), PS_Pintura_Roja (#D36F59, franja y cola), PS_Hierro_Oxidado
(#B38161), PS_Ventana (#59696F), PS_Madera_Seca (#BCA486), PS_Goma (#4B4B50).
```

### 8. Arco de roca

```
Raíz: Hito_Arco. Arco natural de arenisca, 20 m de ancho, 7 de fondo y 12 de alto, máximo 2500
triángulos. Irregular y asimétrico, con una pata más gruesa. El hueco mide como mínimo 9 m de ancho
y 7 de alto, libre y sin rocas en el suelo: un coche pasa saltando por debajo.
Estratos horizontales marcados, alternando los dos materiales por bandas. Base más ancha.
Piezas: Arco_Pata_I, Arco_Pata_D, Arco_Puente, Rocas (5 o 6 caídas, fuera del paso). Las tres partes
del arco encajan sin huecos. Todo baja hasta Z=-1.
Materiales: PS_Roca_Clara (#C98F5F), PS_Roca_Oscura (#9C6240).
```
