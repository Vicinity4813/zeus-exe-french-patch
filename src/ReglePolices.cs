// Regle des polices de l'edition francaise (police choisie selon le texte, comme Sierra), regles propres a certains textes
// et fenetres elargies (Finances, Culture, messages, boutons des didacticiels), pour la compilation anglaise 2.1.4.0.
// Les routines vont en fin de .rdata (0x5E73C0) : au-dela de sa taille virtuelle, mais dans sa partie brute du fichier.
// Les 8 premiers octets de text_draw (0x508800) et de text_draw_wrapped (0x5090A0) restent ceux de l'exe d'origine : leurs
// crochets sont poses plus loin dans la fonction (0x50881B et 0x5090AB), pour que les outils qui reconnaissent ces
// fonctions par leurs premiers octets (Pericles, par exemple) les retrouvent. Les exe patches par la version 1.1, qui
// posait ces crochets a l'entree des fonctions, sont reconnus et laisses tels quels (format 1.1).
// Reglages :
//   Règle : 1>10+3 2>14+3 3>13+3 4>14+3 5>8+3 6>1+7 9>12+3
//   Texte 31/0 : police 6>1 dx 0 dy 7
//   Texte 13/5 : police inchangée dx -25 dy 0
//   Texte 287/2 : police inchangée dx -25 dy 0
//   Texte 61/1-12 : police 3>13 dx 0 dy 3
//   Texte 174/* : police 1>10 dx 0 dy 3
//   Fenêtre finances : largeur +4 dx -43 texte 0
//   Fenêtre culture : largeur +4 dx 0 texte 0
//   Fenêtre didacticiels : largeur +1 dx -5 texte -16
//   Fenêtre messages : largeur +5 dx 40 texte -40
//   Fenêtre des objectifs : largeur +3 cases (+48 px), colonne d'état et boutons du bas décalés
//   Fenêtres des bâtiments (comme l'édition française) : largeur +8 cases, 64 px plus à gauche ; greniers, entrepôts,
//   quais et comptoirs de commerce : largeur +7 cases ; salle des héros inchangée
//   Historique de la population : date de droite 20 px plus à gauche (comme l'édition française)
//   Liste des messages : largeur +10 cases (6 de plus que l'édition française, pour les titres longs), année à 82 px comme
//   elle, sujet à 212 px (200 dans l'édition française, où il touche la date), texte d'aide élargi
//   Boutons d'achat et de vente (quais et comptoirs) : polices de l'édition française, 10 et 11 au lieu de 1 et 15
using System;
using System.Collections.Generic;

public static class ReglePolices
{
    // Nom du premier endroit qui a empeche la regle des polices (dernier Build), ou null.
    public static string Skipped;

    // Vrai si l'exe a ete patche par la version 1.1 (crochets a l'entree de text_draw_wrapped) : ses endroits sont alors
    // ceux de la 1.1, a l'etat patche, et rien n'y est reecrit.
    public static bool Legacy;

    // Tout ou rien, car un crochet sans ses routines planterait : liste vide si un autre patch a touche un endroit requis.
    public static List<Site> Build(byte[] exe)
    {
        Skipped = null;
        List<Site> s = Sites(exe, new Pe(exe));
        foreach (Site x in s)
            if (x.Required && x.StateIn(exe) == SiteState.Other) { Skipped = x.Name; return new List<Site>(); }
        return s;
    }

    static List<Site> Sites(byte[] exe, Pe pe)
    {
        List<Site> s = new List<Site>();
        Legacy = IsV11(exe, pe);
        if (Legacy)
        {
            s.Add(Make(pe, new object[] { RoutinesVa, true, new string('0', Routines11.Length), Routines11, "règle des polices : routines ajoutées" }));
            foreach (object[] e in TableV11) s.Add(Make(pe, e));
        }
        else
        {
            s.AddRange(Hooks(pe));
        }
        foreach (object[] e in Table) s.Add(Make(pe, e));
        s.AddRange(Windows(pe));
        // en-tete de .rdata : taille virtuelle portee a toute la partie brute, execution et ecriture permises
        // (les routines ecrivent dans leurs variables)
        int i = pe.Names.IndexOf(".rdata");
        if (i < 0) throw new Exception(L.T("section .rdata introuvable", ".rdata section not found"));
        uint[] r = pe.Secs[i];
        int hdr = (int)r[5];
        uint vs = BitConverter.ToUInt32(exe, hdr + 8), fl = BitConverter.ToUInt32(exe, hdr + 36);
        s.Add(new Site("en-tête .rdata (taille)", hdr + 8, BitConverter.GetBytes(vs), BitConverter.GetBytes(Math.Max(vs, r[3]))));
        s.Add(new Site("en-tête .rdata (attributs)", hdr + 36, BitConverter.GetBytes(fl), BitConverter.GetBytes(fl | 0xA0000000u)));
        return s;
    }

    static Site Make(Pe pe, object[] e)
    {
        Site x = new Site((string)e[4], pe.Off((uint)e[0]), FromHex((string)e[2]), FromHex((string)e[3]));
        x.Required = (bool)e[1];
        return x;
    }

    // Exe patche par la 1.1 : l'entree de text_draw_wrapped est le saut de la 1.1.
    static bool IsV11(byte[] exe, Pe pe)
    {
        int o = pe.Off(0x005090A0u);
        byte[] v = FromHex("E9CBE80D0090");
        if (o < 0 || o + v.Length > exe.Length) return false;
        for (int i = 0; i < v.Length; i++) if (exe[o + i] != v[i]) return false;
        return true;
    }

    // Routines et crochets de text_draw et text_draw_wrapped, poses apres les 8 premiers octets de chaque fonction.
    //  text_draw : le crochet se fait en 0x50881B, la ou se rejoignent les deux chemins de la fonction (avec ou sans
    //   l'ancien bloc de debogage). La routine refait ce bloc (lea, lea, push, push, appel de la routine des textes
    //   0x5E7930, add esp 8), puis l'instruction deplacee (mov edx,[12BC820]).
    //  text_draw_wrapped : le crochet se fait en 0x5090AB (push esi, push edi, mov [esp+10],1 deplaces). La routine appelle
    //   la routine commune 0x5E7860 avec les memes parametres qu'a l'entree (esi : les arguments, decales de 0x14 par les
    //   cinq push), puis relit l'ordonnee dans ebx, copiee avant le crochet, car la routine peut la changer.
    static List<Site> Hooks(Pe pe)
    {
        byte[] r11 = FromHex(Routines11);
        uint extra = (RoutinesVa + (uint)r11.Length + 15) & ~15u;
        Asm a = new Asm(extra);
        a.Label("td");
        a.Emit(0x8D, 0x44, 0x24, 0x10, 0x8D, 0x4C, 0x24, 0x14, 0x50, 0x51);   // lea eax,[esp+10] ; lea ecx,[esp+14] ; push eax ; push ecx
        a.CallAbs(0x005E7930);                                                 // routine des textes
        a.Emit(0x83, 0xC4, 0x08, 0x8B, 0x15, 0x20, 0xC8, 0x2B, 0x01);          // add esp,8 ; mov edx,[12BC820]
        a.JmpAbs(0x00508821);
        a.Align(16);
        a.Label("tw");
        a.Emit(0x56, 0x57, 0x60, 0x8D, 0x74, 0x24, 0x38, 0x8D, 0x7E, 0x10, 0x33, 0xDB, 0x33, 0xED);   // push esi ; push edi ; pushad ; lea esi,[esp+38] ; lea edi,[esi+10] ; xor ebx,ebx ; xor ebp,ebp
        a.CallAbs(0x005E7860);                                                 // routine commune
        a.Emit(0x61, 0x8B, 0x5C, 0x24, 0x20, 0xC7, 0x44, 0x24, 0x10, 0x01, 0x00, 0x00, 0x00);          // popad ; mov ebx,[esp+20] ; mov dword [esp+10],1
        a.JmpAbs(0x005090B5);
        byte[] code = a.Build();
        uint gap = extra - RoutinesVa;
        byte[] all = new byte[gap + (uint)code.Length];
        Array.Copy(r11, all, r11.Length);
        for (uint i = (uint)r11.Length; i < gap; i++) all[i] = 0xCC;
        Array.Copy(code, 0, all, gap, code.Length);
        List<Site> s = new List<Site>();
        s.Add(new Site("règle des polices : routines ajoutées", pe.Off(RoutinesVa), new byte[all.Length], all));
        s.Add(new Site("règles par texte : crochet des textes (après l'entrée)", pe.Off(0x0050881Bu), FromHex("8B1520C82B01"), Jmp(0x0050881Bu, a.Addr("td"), 1)));
        s.Add(new Site("règles par texte : paragraphes (après l'entrée)", pe.Off(0x005090ABu), FromHex("5657C744241001000000"), Jmp(0x005090ABu, a.Addr("tw"), 5)));
        return s;
    }

    // Fenetres de batiment elargies. La routine qui fixe leur place et leur taille (0x5715A0 : largeur [FFA174] en cases de
    // 16 px, abscisse [FFA17C]) n'est pas modifiee : ses deux appels passent par une routine qui l'appelle, puis ajuste le
    // resultat selon le type du batiment, seulement pour une fenetre de batiment ([FFA13C] = 2). Le type est le mot en
    // (table des types) + rang [FFA158] * 280 ; l'adresse de cette table (0x92E668 a l'origine) est lue dans l'instruction
    // du jeu en 0x5716E8, pour suivre un patch qui deplace la table des batiments. Valeurs de l'edition francaise :
    //   grenier, entrepot (0x39, 0x3A), quai et comptoir de commerce (0x3D, 0x3E) : +7 cases ;
    //   salle des heros (0x7D) : inchangee ;
    //   tous les autres batiments : +8 cases, 64 px plus a gauche (jamais hors de l'ecran).
    static List<Site> Windows(Pe pe)
    {
        Asm a = new Asm(WindowsVa);
        a.CallAbs(0x005715A0);                                                 // routine d'origine
        a.Emit(0x83, 0x3D, 0x3C, 0xA1, 0xFF, 0x00, 0x02);                      // cmp dword [FFA13C],2
        a.Jcc(0x75, "fin");
        a.Emit(0xA1, 0x58, 0xA1, 0xFF, 0x00);                                  // mov eax,[FFA158]
        a.Emit(0x69, 0xC0, 0x18, 0x01, 0x00, 0x00);                            // imul eax,eax,280
        a.Emit(0x03, 0x05, 0xEC, 0x16, 0x57, 0x00);                            // add eax,[5716EC] : adresse des types
        a.Emit(0x0F, 0xB7, 0x00);                                              // movzx eax,word [eax]
        a.Emit(0x83, 0xF8, 0x7D); a.Jcc(0x74, "fin");                          // cmp eax,7Dh ; je : salle des heros
        a.Emit(0x83, 0xE8, 0x39);                                              // sub eax,39h
        a.Emit(0x83, 0xF8, 0x01); a.Jcc(0x76, "stock");                        // 39h, 3Ah
        a.Emit(0x83, 0xE8, 0x04);                                              // sub eax,4
        a.Emit(0x83, 0xF8, 0x01); a.Jcc(0x76, "stock");                        // 3Dh, 3Eh
        a.Emit(0x83, 0x05, 0x74, 0xA1, 0xFF, 0x00, 0x08);                      // add dword [FFA174],8 : tous les autres
        a.Emit(0x83, 0x2D, 0x7C, 0xA1, 0xFF, 0x00, 0x40);                      // sub dword [FFA17C],40h
        a.Jcc(0x79, "fin");                                                    // jns
        a.Emit(0x83, 0x25, 0x7C, 0xA1, 0xFF, 0x00, 0x00);                      // and dword [FFA17C],0
        a.Label("fin");
        a.Emit(0xC3);
        a.Label("stock");
        a.Emit(0x83, 0x05, 0x74, 0xA1, 0xFF, 0x00, 0x07, 0xC3);                // add dword [FFA174],7 ; ret
        byte[] code = a.Build();
        List<Site> s = new List<Site>();
        s.Add(new Site("fenêtres des bâtiments : routine ajoutée", pe.Off(WindowsVa), new byte[code.Length], code));
        s.Add(new Site("fenêtres des bâtiments : à l'ouverture", pe.Off(0x00571E18u), FromHex("E883F7FFFF"), CallTo(0x00571E18u, WindowsVa)));
        s.Add(new Site("fenêtres des bâtiments : bâtiment suivant ou précédent", pe.Off(0x005B1D9Eu), FromHex("E8FDF7FBFF"), CallTo(0x005B1D9Eu, WindowsVa)));
        return s;
    }

    // call rel32 de « from » vers « to ».
    static byte[] CallTo(uint from, uint to)
    {
        byte[] r = Jmp(from, to, 0);
        r[0] = 0xE8;
        return r;
    }

    // jmp rel32 de « from » vers « to », suivi de « nops » nop.
    static byte[] Jmp(uint from, uint to, int nops)
    {
        byte[] r = new byte[5 + nops];
        r[0] = 0xE9;
        Array.Copy(BitConverter.GetBytes((int)(to - (from + 5))), 0, r, 1, 4);
        for (int i = 0; i < nops; i++) r[5 + i] = 0x90;
        return r;
    }

    static byte[] FromHex(string h)
    {
        byte[] b = new byte[h.Length / 2];
        for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(h.Substring(2 * i, 2), 16);
        return b;
    }

    // Endroits : adresse, indispensable, octets d'origine, octets du patch, nom.

    const uint RoutinesVa = 0x005E73C0u;
    const uint WindowsVa = 0x005E7A00u;     // routine des fenetres de batiment, apres les routines des textes

    // Routines de la 1.1 (de 0x5E73C0 a 0x5E79AF) ; les routines des nouveaux crochets sont ajoutees apres (Hooks).
    const string Routines11 = "FF0A0E0D0E0801FFFF0CFFFFFFFFFFFFFF0003030303030700000300000000000000CCCCCCCCCCCCCCCCCCCCCCCCCCCC8B35ECFB2A0185F674208B0D20C82B014183F9117605B91100000033D23BD173093944D604740642EBF383CAFFC3CCCC608B4424248B00E8C4FFFFFF85D278310FB68AC0735E0080F9FF74253B0D20C82B01771D8B35ECFB2A018B44CE048B5C242489030FBE82D1735E008B5C2428010361C3CCCCCCCCCCCCCCCCCCCCCCCCCC6683B8B03CF1000074186683B8B03CF10002740E0FBF80CC3CF1006A00E967BEF0FF0FBF80CC3CF1006A01E959BEF0FFFF742418FF742418FF742418FF742418FF742418FF742418E81500000083C418506A0054FF742418E853FFFFFF83C40C58C38A542410A120C82B01E919E6FCFFFF742418FF742418FF742418FF742418FF742418FF742418E81500000083C418506A0054FF742418E813FFFFFF83C40C58C38A4C2410A120C82B01E9F9E8FCFFFF742418FF742418FF742418FF742418FF742418FF742418E81500000083C418506A0054FF742414E8D3FEFFFF83C40C58C3A120C82B01E949EAFCFFCCCCCCCCFF742418FF742418FF742418FF742418FF742418FF742418E81500000083C418506A0054FF742414E893FEFFFF83C40C58C3A120C82B01E9C9ECFCFFCCCCCCCCFF742418FF742418FF742418FF742418FF742418FF742418E81500000083C418506A0054FF742418E853FEFFFF83C40C58C3A120C82B01E979EDFCFFCCCCCCCCFF742418FF742418FF742418FF742418FF742418FF742418E81500000083C418506A0054FF742414E813FEFFFF83C40C58C38A44240C84C0E9A9EFFCFFCCCCCCFF742418FF742418FF742418FF742418FF742418FF742418E81500000083C418506A0054FF742414E8D3FDFFFF83C40C58C3A144B5FE00E939F0FCFFCCCCCCCCFF742418FF742418FF742418FF742418FF742418FF742418E81500000083C418506A0054FF742418E893FDFFFF83C40C58C38A4424108B0D20C82B01E999F0FCFFCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCFF742418FF742418FF742418FF742418FF742418FF742418E81500000083C418506A0054FF742414E843FDFFFF83C40C58C3A120C82B01E949F1FCFFCCCCCCCCFF742418FF742418FF742418FF742418FF742418FF742418E81500000083C418506A0054FF742414E803FDFFFF83C40C58C3566A016A01E9A9F2FCFFCCCCCCCCFF742418FF742418FF742418FF742418FF742418FF742418E81500000083C418506A0054FF742418E8C3FCFFFF83C40C58C35153555657E979F3FCFF000000000000000005000000FFFFFFFF000000001F0000000000010600000700FFFFFFFF000000000D0005000500FFFFE7FF0000FFFFFFFF000000001F0102000200FFFFE7FF0000FFFFFFFF000000003D0001000C000D0300000300FFFFFFFF00000000AE000000FFFF0A0100000300CCCCCCCC60A1649FF2003B0570775E00746AA370775E0085C07461BE78775E008B3D74775E0085FF74520FB75E088B2CDD347FF2000FB7460A3BC573300FB74E0C3BCD72038D4DFF515053B8F07B5000FFD083C4088906595153B8F07B5000FFD083C40889460483C6144FEBB9C706FFFFFFFFC7460400000000EBEB61C3CCCCCCCCCCCC8B068B0D6C775E0085C9740F3BC8750BC7056C775E0000000000C3E860FFFFFF833D70775E0000740F8B068B0D74775E00BA78775E00EB1285DB740D8D46085057E87AFBFFFF83C408C385C974EA3B0272053B4204760683C21449EBED50510FB64A0F80F9FF741D3B0D20C82B017711A1ECFB2A0185C074088B44C8043B0774045958EBD259580FB64A0E80F9FF74173B0D20C82B01770FA1ECFB2A0185C074068B44C80489070FBF42100146040FBF421201460885ED74078B06A36C775E00C3CCCCCCCCCCCCCCCCCCCCCCCCCCCCCC608B7C24248B74242883EE080FB65E1433EDE819FFFFFF61C3CCCCCCCCCCCCCC608B7C24248B74242883EE080FB65E18BD01000000E8F6FEFFFF61C3CCCCCCCC608D7424248D7E1033DB33EDE8DFFEFFFF6151538B5C2414E91917F2FFCCCCCC608D7424248D7E1033DBBD01000000E8BCFEFFFF61568B742418E9161BF2FF";

    // Endroits de la 1.1 (crochets a l'entree des fonctions), reconnus pour ne pas les patcher une deuxieme fois.
    static readonly object[][] TableV11 = {
        new object[] { 0x00508813u, true, "E8E887EFFF", "E818F10D00", "règle des polices : textes" },
        new object[] { 0x00508807u, true, "7412", "9090", "règles par texte : crochet des textes pour chaque texte" },
        new object[] { 0x005090A0u, true, "51538B5C2414", "E9CBE80D0090", "règles par texte : paragraphes" },
    };

    static readonly object[][] Table = {
        new object[] { 0x00508682u, true, "E87989EFFF", "E8C9F20D00", "règle des polices : textes centrés" },
        new object[] { 0x00508676u, true, "7412", "9090", "règles par texte : crochet des textes centrés pour chaque texte" },
        new object[] { 0x005094C0u, true, "568B742418", "E9CBE40D00", "règles par texte : textes alignés à droite" },
        new object[] { 0x004F32F0u, true, "0FBF80CC3CF1006A00", "E97B410F0090909090", "règle des polices : titre des messages" },
        new object[] { 0x005B5AF0u, true, "8A542410A120C82B01", "E9AB19030090909090", "règle des polices : boutons 01" },
        new object[] { 0x005B5E10u, true, "8A4C2410A120C82B01", "E9CB16030090909090", "règle des polices : boutons 02" },
        new object[] { 0x005B5FA0u, true, "A120C82B01", "E97B150300", "règle des polices : boutons 03" },
        new object[] { 0x005B6260u, true, "A120C82B01", "E9FB120300", "règle des polices : boutons 04" },
        new object[] { 0x005B6350u, true, "A120C82B01", "E94B120300", "règle des polices : boutons 05" },
        new object[] { 0x005B65C0u, true, "8A44240C84C0", "E91B10030090", "règle des polices : boutons 06" },
        new object[] { 0x005B6690u, true, "A144B5FE00", "E98B0F0300", "règle des polices : boutons 07" },
        new object[] { 0x005B6730u, true, "8A4424108B0D20C82B01", "E92B0F03009090909090", "règle des polices : boutons 08" },
        new object[] { 0x005B6830u, true, "A120C82B01", "E97B0E0300", "règle des polices : boutons 09" },
        new object[] { 0x005B69D0u, true, "566A016A01", "E91B0D0300", "règle des polices : boutons 10" },
        new object[] { 0x005B6AE0u, true, "5153555657", "E94B0C0300", "règle des polices : boutons 11" },
        new object[] { 0x00598162u, false, "83F801", "83F80A", "police « Gros carré » (éditeur)" },
        new object[] { 0x0059816Cu, false, "83C008", "83C050", "police « Gros carré » (éditeur, rang)" },
        new object[] { 0x0059520Au, true, "C705D4FE0D0121000000", "C705D4FE0D0125000000", "fenêtre finances : largeur" },
        new object[] { 0x0059524Fu, true, "BF21000000", "BF25000000", "fenêtre finances : largeur à l'ouverture" },
        new object[] { 0x00595277u, true, "6A21", "6A25", "fenêtre finances : largeur du cadre" },
        new object[] { 0x0059521Eu, true, "8D72E2", "8D72B7", "fenêtre finances : position" },
        new object[] { 0x00594BE2u, true, "C705D4FE0D0120000000", "C705D4FE0D0124000000", "fenêtre culture : largeur" },
        new object[] { 0x00594C0Au, true, "B920000000", "B924000000", "fenêtre culture : largeur à l'ouverture" },
        new object[] { 0x00594C32u, true, "6A20", "6A24", "fenêtre culture : largeur du cadre" },
        new object[] { 0x00594818u, true, "C705D4FE0D0120000000", "C705D4FE0D0124000000", "fenêtre culture courte : largeur" },
        new object[] { 0x00594879u, true, "BF20000000", "BF24000000", "fenêtre culture courte : largeur à l'ouverture" },
        new object[] { 0x005948A2u, true, "6A20", "6A24", "fenêtre culture courte : largeur du cadre" },
        new object[] { 0x0059BBF1u, true, "6A22", "6A27", "fenêtre des messages : largeur du cadre" },
        new object[] { 0x005EE628u, true, "A7001E0003013700C026400000104000000000010000000000000000A7003C0003015500C026400000104000000000010100000000000000A7005A0003017300C026400000104000000000010200000000000000A700780003019100C026400000104000000000010300000000000000A70096000301AF00C026400000104000000000010400000000000000A700B4000301CD00C026400000104000000000010500000000000000A700D2000301EB00C026400000104000000000010600000000000000A700F00003010901C026400000104000000000010700000000000000A7000E0103012701C026400000104000000000010800000000000000A7002C0103014501C026400000104000000000010900000000000000", "CF001E002B013700C026400000104000000000010000000000000000CF003C002B015500C026400000104000000000010100000000000000CF005A002B017300C026400000104000000000010200000000000000CF0078002B019100C026400000104000000000010300000000000000CF0096002B01AF00C026400000104000000000010400000000000000CF00B4002B01CD00C026400000104000000000010500000000000000CF00D2002B01EB00C026400000104000000000010600000000000000CF00F0002B010901C026400000104000000000010700000000000000CF000E012B012701C026400000104000000000010800000000000000CF002C012B014501C026400000104000000000010900000000000000", "fenêtre des messages : boutons de gauche" },
        new object[] { 0x0059BC5Au, true, "6867FFFFFF", "683FFFFFFF", "fenêtre des messages : libellés" },
        new object[] { 0x0052C0DFu, true, "6A25", "6A28", "fenêtre des objectifs : cadre" },
        new object[] { 0x0052C121u, true, "6830020000", "6860020000", "fenêtre des objectifs : largeur du texte du haut (1)" },
        new object[] { 0x0052C14Fu, true, "6830020000", "6860020000", "fenêtre des objectifs : largeur du texte du haut (2)" },
        new object[] { 0x0052C16Du, true, "6A24", "6A27", "fenêtre des objectifs : largeur du bandeau" },
        new object[] { 0x0052C301u, true, "6850020000", "6880020000", "fenêtre des objectifs : largeur des textes centrés (1)" },
        new object[] { 0x0052C32Eu, true, "6850020000", "6880020000", "fenêtre des objectifs : largeur des textes centrés (2)" },
        new object[] { 0x0052C3FFu, true, "6850020000", "6880020000", "fenêtre des objectifs : largeur des textes centrés (3)" },
        new object[] { 0x0052C42Au, true, "6850020000", "6880020000", "fenêtre des objectifs : largeur des textes centrés (4)" },
        new object[] { 0x0052C37Bu, true, "8D8752010000", "8D8782010000", "fenêtre des objectifs : en-tête de la colonne d'état" },
        new object[] { 0x0052C47Fu, true, "6A23", "6A26", "fenêtre des objectifs : largeur de l'encart des buts" },
        new object[] { 0x0052CAB3u, true, "C705888CEF0050020000", "C705888CEF0080020000", "fenêtre des objectifs : largeur du texte et de l'ascenseur" },
        new object[] { 0x0052C9BBu, true, "83C1A2", "83C1D2", "fenêtre des objectifs : colonne d'état" },
        new object[] { 0x0052C821u, true, "83C196", "83C1C6", "fenêtre des objectifs : cadre de l'état" },
        new object[] { 0x0052BF32u, true, "83C096", "83C0C6", "fenêtre des objectifs : souris sur l'état (1)" },
        new object[] { 0x0052BF56u, true, "83C296", "83C2C6", "fenêtre des objectifs : souris sur l'état (2)" },
        new object[] { 0x006408D8u, true, "1800E601C800FF01", "3000E601E000FF01", "fenêtre des objectifs : bouton 1 du bas (recentré)" },
        new object[] { 0x006408F4u, true, "D000E6018001FF01", "E800E6019801FF01", "fenêtre des objectifs : bouton 2 du bas (recentré)" },
        new object[] { 0x00640910u, true, "8801E6013802FF01", "A001E6015002FF01", "fenêtre des objectifs : bouton 3 du bas (recentré)" },
        new object[] { 0x0064092Cu, true, "B000CA01A001E301", "C800CA01B801E301", "fenêtre des objectifs : bouton 4 du bas (recentré)" },
        new object[] { 0x0065C348u, true, "55006C0055018500C0EC5B000010400000000001000000000000000055009F005501B800C0EC5B00001040000000000101000000000000005500D2005501EB00C0EC5B00001040000000000102000000000000005500050155011E01C0EC5B00001040000000000103000000000000005500380155015101C0EC5B000010400000000001040000000000000055006B0155018401C0EC5B000010400000000001050000000000000055009E015501B701C0EC5B00001040000000000106000000000000005500D1015501EA01C0EC5B0000104000000000010700000000000000", "50006C0060018500C0EC5B000010400000000001000000000000000050009F006001B800C0EC5B00001040000000000101000000000000005000D2006001EB00C0EC5B00001040000000000102000000000000005000050160011E01C0EC5B00001040000000000103000000000000005000380160015101C0EC5B000010400000000001040000000000000050006B0160018401C0EC5B000010400000000001050000000000000050009E016001B701C0EC5B00001040000000000106000000000000005000D1016001EA01C0EC5B0000104000000000010700000000000000", "boutons des didacticiels (gauche) : rectangles" },
        new object[] { 0x005B3DEBu, true, "83F90F", "83F90B", "bouton d'import : police (nombre, 1)" },
        new object[] { 0x005B3DF6u, true, "8D4A78", "8D4A58", "bouton d'import : police (1)" },
        new object[] { 0x005B3E06u, true, "83F901", "83F90A", "bouton d'import : police (nombre, 2)" },
        new object[] { 0x005B3E11u, true, "83C108", "83C150", "bouton d'import : police (2)" },
        new object[] { 0x005B41B9u, true, "83F90F", "83F90B", "bouton d'export : police (nombre, 1)" },
        new object[] { 0x005B41C4u, true, "83C178", "83C158", "bouton d'export : police (1)" },
        new object[] { 0x005B41D4u, true, "83F901", "83F90A", "bouton d'export : police (nombre, 2)" },
        new object[] { 0x005B41DFu, true, "8D4A08", "8D4A50", "bouton d'export : police (2)" },
        new object[] { 0x005BE9BAu, true, "6ABF", "6AAF", "boutons des didacticiels (gauche) : texte" },
        new object[] { 0x0065C428u, true, "CC016C00CC028500C0EC5B0000104000000000010000000001000000CC019F00CC02B800C0EC5B0000104000000000010100000001000000CC01D200CC02EB00C0EC5B0000104000000000010200000001000000CC010501CC021E01C0EC5B0000104000000000010300000001000000CC013801CC025101C0EC5B0000104000000000010400000001000000CC016B01CC028401C0EC5B0000104000000000010500000001000000CC019E01CC02B701C0EC5B0000104000000000010600000001000000CC01D101CC02EA01C0EC5B0000104000000000010700000001000000", "C7016C00D7028500C0EC5B0000104000000000010000000001000000C7019F00D702B800C0EC5B0000104000000000010100000001000000C701D200D702EB00C0EC5B0000104000000000010200000001000000C7010501D7021E01C0EC5B0000104000000000010300000001000000C7013801D7025101C0EC5B0000104000000000010400000001000000C7016B01D7028401C0EC5B0000104000000000010500000001000000C7019E01D702B701C0EC5B0000104000000000010600000001000000C701D101D702EA01C0EC5B0000104000000000010700000001000000", "boutons des didacticiels (droite) : rectangles" },
        new object[] { 0x005BEA36u, true, "6ABD", "6AAD", "boutons des didacticiels (droite) : texte" },
        new object[] { 0x00593BF9u, true, "8D977C010000", "8D9768010000", "historique de la population : date de droite (mois)" },
        new object[] { 0x00593C19u, true, "8D94397C010000", "8D943968010000", "historique de la population : date de droite (année)" },
        new object[] { 0x00522387u, true, "C7051837FD0025000000", "C7051837FD002F000000", "liste des messages : largeur de la fenêtre" },
        new object[] { 0x0052239Bu, true, "C7050837FD0021000000", "C7050837FD002B000000", "liste des messages : largeur de la liste" },
        new object[] { 0x00522375u, true, "0510020000", "05B0020000", "liste des messages : ascenseur" },
        new object[] { 0x00522507u, true, "05AA000000", "05D4000000", "liste des messages : en-tête « Sujet »" },
        new object[] { 0x005228AAu, true, "83C048", "83C052", "liste des messages : année" },
        new object[] { 0x00522924u, true, "81C1B4000000", "81C1D4000000", "liste des messages : sujet" },
        new object[] { 0x0052254Du, true, "83EA32", "83C232", "liste des messages : largeur du texte d'aide" },
        new object[] { 0x0052255Du, true, "83C028", "83C00A", "liste des messages : place du texte d'aide" },
    };
}
