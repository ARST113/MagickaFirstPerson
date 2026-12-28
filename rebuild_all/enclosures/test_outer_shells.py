import math
import unittest
from add_outer_shells import shell_vertices


class OuterShellTests(unittest.TestCase):
    def test_closed_inward_box(self):
        vertices=shell_vertices((-4,-2,-7),(8,12,9),.2)
        self.assertEqual(len(vertices),36)
        center=(2,5,1)
        area=0
        for i in range(0,36,3):
            p,q,r=vertices[i:i+3]
            normal=p[3:6]
            self.assertAlmostEqual(sum(v*v for v in normal),1)
            self.assertGreater(sum((center[k]-p[k])*normal[k] for k in range(3)),0)
            a=[q[k]-p[k] for k in range(3)]; b=[r[k]-p[k] for k in range(3)]
            cross=(a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])
            self.assertGreater(sum(cross[k]*normal[k] for k in range(3)),0)
            area+=math.sqrt(sum(v*v for v in cross))*.5
        self.assertEqual(area,2*(12*14+14*16+12*16))


if __name__=='__main__':
    unittest.main()
