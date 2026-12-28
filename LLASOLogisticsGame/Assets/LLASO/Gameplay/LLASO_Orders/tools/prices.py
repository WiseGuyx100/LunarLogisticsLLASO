"""Shop prices in US dollars, per item as the shop sells it (the pack, not one sock). Delivery to the Moon is NOT included.

S = normal store or catalog price. E = estimate for a space-rated part, because nobody publishes a price for it.
P = published figure. Looked up in December 2026:
  spacesuit         $15-25 million to build one more of the current design (R. Buffington, NASA, reported; EVA-01 uses the middle)
  freeze-dried meal $10.49 to $12.49 a pouch (mountainhouse.com)
  camera, 2 lenses  Nikon Z9 $5,197, f/2.8 zooms $1,997 and $2,097 (petapixel.com, 2026-01-30)
  microscope        $1,105 biological microscope (conductscience.com)
"""
P = {
    "FOOD-01": (280, "S"), "FOOD-02": (380, "S"), "FOOD-03": (400, "S"), "FOOD-04": (260, "S"), "FOOD-05": (260, "S"),
    "FOOD-06": (240, "S"), "FOOD-07": (200, "S"), "FOOD-08": (180, "S"), "FOOD-09": (110, "S"), "FOOD-10": (45, "S"),
    "FOOD-11": (60, "S"), "FOOD-12": (45, "S"), "FOOD-13": (330, "S"), "FOOD-14": (35, "S"),
    "WATER-01": (8000, "E"), "WATER-02": (8000, "E"), "WATER-03": (8000, "E"),
    "GAS-01": (250000, "E"), "GAS-02": (250000, "E"), "GAS-03": (250000, "E"),
    "CLOTH-01": (60, "S"), "CLOTH-02": (70, "S"), "CLOTH-03": (90, "S"), "CLOTH-04": (35, "S"), "CLOTH-05": (50, "S"),
    "CLOTH-06": (55, "S"), "CLOTH-07": (90, "S"), "CLOTH-08": (140, "S"), "CLOTH-09": (60, "S"), "CLOTH-10": (190, "S"),
    "HYG-01": (15, "S"), "HYG-02": (60, "S"), "HYG-03": (35, "S"), "HYG-04": (35, "S"), "HYG-05": (25, "S"), "HYG-06": (130, "S"),
    "HYG-07": (15, "S"), "HYG-08": (20, "S"), "HYG-09": (60, "S"), "HYG-10": (50, "S"), "HYG-11": (45, "S"),
    "CREW-01": (200, "S"), "CREW-02": (250, "S"), "CREW-03": (900, "S"), "CREW-04": (40, "S"),
    "MED-01": (40, "S"), "MED-02": (180, "S"), "MED-03": (75, "S"), "MED-04": (60, "S"), "MED-05": (350, "S"), "MED-06": (450, "S"),
    "MED-07": (300, "S"),
    "WASTE-01": (20, "S"), "WASTE-02": (1500, "E"), "WASTE-03": (900, "E"), "WASTE-04": (250, "E"),
    "EMER-01": (4000, "E"), "EMER-02": (12000, "E"),
    "EVA-01": (20000000, "P"), "EVA-02": (250000, "E"), "EVA-03": (400, "E"), "EVA-04": (150, "E"), "EVA-05": (90000, "E"),
    "EVA-06": (60000, "E"), "EVA-07": (15000, "E"), "EVA-08": (100000, "E"), "EVA-09": (2500, "E"), "EVA-10": (45000, "E"),
    "EVA-11": (1500000, "E"), "EVA-12": (120000, "E"), "EVA-13": (40000, "E"), "EVA-14": (6000, "E"), "EVA-15": (8000, "E"),
    "EVA-16": (12000, "E"), "EVA-17": (6000, "E"), "EVA-18": (9000, "E"), "EVA-19": (8000, "E"), "EVA-20": (15000, "E"),
    "EVA-21": (7500, "E"), "EVA-22": (10000, "E"), "EVA-23": (2000, "E"), "EVA-24": (4000, "E"),
    "MAINT-01": (3500, "E"), "MAINT-02": (750000, "E"), "MAINT-03": (350000, "E"), "MAINT-04": (15000, "E"), "MAINT-05": (40000, "E"),
    "MAINT-06": (8000, "E"), "MAINT-07": (6000, "E"), "MAINT-08": (5000, "E"), "MAINT-09": (30000, "E"), "MAINT-10": (120000, "E"),
    "MAINT-11": (700, "S"), "MAINT-12": (450, "S"), "MAINT-13": (600, "S"), "MAINT-14": (300, "S"), "MAINT-15": (900, "S"),
    "MAINT-16": (350, "S"), "MAINT-17": (250, "S"),
    "POWER-01": (20000, "E"), "FAB-01": (250, "S"), "FAB-02": (600, "S"),
    "SCI-01": (25000, "E"), "SCI-02": (4700, "S"), "SCI-03": (1500000, "E"), "SCI-04": (5000000, "E"), "SCI-05": (1100, "S"),
    "SCI-06": (8000, "E"), "SCI-07": (9000, "S"), "SCI-08": (75000, "E"), "SCI-09": (20000, "E"), "SCI-10": (1500, "E"),
    "SCI-11": (35000, "E"), "SCI-12": (2500, "E"), "SCI-13": (600, "S"),
    "COLD-01": (900000, "E"),
}
BASIS = {"S": "Store price", "E": "Estimate", "P": "Published"}
