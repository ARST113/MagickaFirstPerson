import bpy

for material in sorted(bpy.data.materials, key=lambda item: item.name):
    if not material.users:
        continue
    images = []
    if material.use_nodes and material.node_tree:
        for node in material.node_tree.nodes:
            if node.type == 'TEX_IMAGE' and node.image:
                images.append(node.image.name)
    print(
        f'MATERIAL={material.name} USERS={material.users} '
        f'BACKFACE_CULLING={getattr(material, "use_backface_culling", None)} '
        f'BLEND_METHOD={getattr(material, "blend_method", None)} '
        f'IMAGES={",".join(sorted(set(images)))}',
        flush=True,
    )
