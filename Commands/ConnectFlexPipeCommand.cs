using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Plumbing;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using SharedParamInjector.UI;

namespace SharedParamInjector.Commands
{
    /// <summary>
    /// Conecta duas famílias com conectores de tubulação flexível.
    /// O algoritmo avalia distância, direção e sentido dos conectores para
    /// determinar o par ótimo de conexão entre as duas famílias.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    [System.Reflection.Obfuscation(Exclude = true, ApplyToMembers = true)]
    public class ConnectFlexPipeCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            UIApplication uiApp = commandData.Application;
            UIDocument uiDoc = uiApp.ActiveUIDocument;
            Document doc = uiDoc.Document;

            try
            {
                // 1. Selecionar dois elementos
                IList<Reference> refs;
                try
                {
                    refs = uiDoc.Selection.PickObjects(
                        ObjectType.Element,
                        new FamilyInstanceSelectionFilter(),
                        "Selecione duas famílias com conectores de tubulação flexível (Ctrl para múltipla seleção)");
                }
                catch (Autodesk.Revit.Exceptions.OperationCanceledException)
                {
                    return Result.Cancelled;
                }

                if (refs.Count != 2)
                {
                    TaskDialog.Show("Seleção inválida", "Selecione exatamente duas famílias.");
                    return Result.Failed;
                }

                Element elemA = doc.GetElement(refs[0].ElementId);
                Element elemB = doc.GetElement(refs[1].ElementId);

                // 2. Obter conectores de tubulação flexível de cada elemento
                List<Connector> connectorsA = GetFlexPipeConnectors(elemA);
                List<Connector> connectorsB = GetFlexPipeConnectors(elemB);

                if (connectorsA.Count == 0)
                {
                    TaskDialog.Show("Sem conector",
                        $"'{GetElementName(elemA)}' não possui conectores de tubulação flexível.");
                    return Result.Failed;
                }

                if (connectorsB.Count == 0)
                {
                    TaskDialog.Show("Sem conector",
                        $"'{GetElementName(elemB)}' não possui conectores de tubulação flexível.");
                    return Result.Failed;
                }

                // 3. Escolher tipo/diâmetro e determinar os pares de conexão
                var allFlexTypes = new FilteredElementCollector(doc)
                    .OfClass(typeof(FlexPipeType))
                    .Cast<FlexPipeType>()
                    .ToList();

                if (allFlexTypes.Count == 0)
                {
                    TaskDialog.Show("Sem tipo de tubulação flexível",
                        "Não há FlexPipeType carregado no projeto.");
                    return Result.Failed;
                }

                var defaults = FlexPipeDefaultsDialog.LoadDefaults();
                string defaultTypeName = defaults.TypeName;
                double defaultDiameterMm = defaults.DiameterMm > 0
                    ? defaults.DiameterMm
                    : GetDefaultDiameterMm(connectorsA, connectorsB);

                var chosenType = allFlexTypes.FirstOrDefault(t =>
                    string.Equals(t.Name, defaultTypeName, StringComparison.OrdinalIgnoreCase))
                    ?? allFlexTypes.OrderBy(t => t.Name).First();
                var selectedTypeId = chosenType.Id;
                var selectedDiameterMm = defaultDiameterMm;

                var pairs = FindBestConnectorPairs(connectorsA, connectorsB);
                if (pairs.Count == 0)
                {
                    TaskDialog.Show("Nenhum par compatível",
                        "Não foi possível encontrar pares de conectores compatíveis entre as famílias.");
                    return Result.Failed;
                }

                // 4. Criar o tubo flexível conectando os dois conectores
                using (Transaction tx = new Transaction(doc, "Conectar Tubulação Flexível"))
                {
                    tx.Start();

                    var fh = tx.GetFailureHandlingOptions();
                    fh.SetFailuresPreprocessor(new WarningSwallower());
                    tx.SetFailureHandlingOptions(fh);

                    int okCount = 0;
                    var errors = new List<string>();

                    foreach (var pair in pairs)
                    {
                        string diagMsg;
                        FlexPipe flexPipe = CreateFlexPipe(
                            doc,
                            pair.ConnectorA,
                            pair.ConnectorB,
                            selectedTypeId,
                            selectedDiameterMm,
                            out diagMsg);

                        if (flexPipe != null)
                        {
                            okCount++;
                        }
                        else if (!string.IsNullOrWhiteSpace(diagMsg))
                        {
                            errors.Add(diagMsg);
                        }
                    }

                    if (okCount == 0)
                    {
                        string detail = errors.Count > 0 ? $"\n\nDetalhe: {errors[0]}" : string.Empty;
                        TaskDialog.Show("Erro", "Não foi possível criar nenhuma conexão." + detail);
                        tx.RollBack();
                        return Result.Failed;
                    }

                    tx.Commit();

                    if (okCount < pairs.Count)
                    {
                        TaskDialog.Show("Conexão parcial",
                            $"Foram criadas {okCount} de {pairs.Count} conexões.");
                    }
                }

                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                return Result.Failed;
            }
        }

        // ---------------------------------------------------------------
        // Helpers
        // ---------------------------------------------------------------

        /// <summary>
        /// Retorna todos os conectores de tubulação flexível (Pipe ou FlexPipe domain) de um elemento.
        /// </summary>
        private static List<Connector> GetFlexPipeConnectors(Element element)
        {
            var result = new List<Connector>();

            ConnectorManager cm = GetConnectorManager(element);
            if (cm == null) return result;

            foreach (Connector c in cm.Connectors)
            {
                if (c.Domain == Domain.DomainPiping)
                    result.Add(c);
            }

            return result;
        }

        private static ConnectorManager GetConnectorManager(Element element)
        {
            if (element is FamilyInstance fi)
                return fi.MEPModel?.ConnectorManager;

            if (element is MEPCurve curve)
                return curve.ConnectorManager;

            return null;
        }

        /// <summary>
        /// Escolhe o par de conectores (um de cada família) que melhor se encaixa
        /// usando o seguinte critério de pontuação:
        ///   score = w_dist * (1 / distância) + w_align * alinhamento_direcional
        ///
        /// "alinhamento_direcional" = cos(ângulo entre o vetor de A→B e a direção do conector A)
        ///                           + cos(ângulo entre o vetor de B→A e a direção do conector B)
        /// Um conector aponta "para fora" da família, portanto o par ideal é aquele
        /// cujos eixos apontam um em direção ao outro (cossenos próximos de 1).
        /// </summary>
        private static List<ConnectorPair> FindBestConnectorPairs(
            List<Connector> connectorsA,
            List<Connector> connectorsB)
        {
            var originalA = connectorsA;
            var originalB = connectorsB;

            // 1) Mantém somente conectores dos lados opostos (critério mais estrito).
            var facingA = GetFacingSideConnectors(connectorsA, connectorsB, 0.85)
                ?? new List<Connector>();
            var facingB = GetFacingSideConnectors(connectorsB, connectorsA, 0.85)
                ?? new List<Connector>();

            // Fallback progressivo de tolerância, sem voltar para os dois lados da família.
            if (facingA.Count == 0 || facingB.Count == 0)
            {
                facingA = GetFacingSideConnectors(connectorsA, connectorsB, 0.60);
                facingB = GetFacingSideConnectors(connectorsB, connectorsA, 0.60);
            }

            if (facingA.Count > 0 && facingB.Count > 0)
            {
                connectorsA = facingA;
                connectorsB = facingB;
            }
            else
            {
                // Se não conseguiu identificar lados opostos, não conecta para evitar
                // criar trechos longos no lado errado.
                return new List<ConnectorPair>();
            }

            // Regra direta pedida: se A (primeiro clique) tem múltiplos conectores
            // e B (segundo clique) tem apenas um, escolher em A o conector mais próximo.
            if (originalA.Count > 1 && originalB.Count == 1)
            {
                var sourceSet = connectorsA.Count > 0 ? connectorsA : originalA;
                var target = originalB[0];

                var nearest = sourceSet
                    .Where(a => AreCompatible(a, target))
                    .OrderBy(a => a.Origin.DistanceTo(target.Origin))
                    .FirstOrDefault();

                if (nearest != null)
                    return new List<ConnectorPair> { new ConnectorPair(nearest, target) };

                return new List<ConnectorPair>();
            }

            // 2) Pareamento 1:1 por menor custo global.
            return FindMinimumDistancePairs(connectorsA, connectorsB);
        }

        private static List<ConnectorPair> FindMinimumDistancePairs(
            List<Connector> connectorsA,
            List<Connector> connectorsB)
        {
            var result = new List<ConnectorPair>();
            if (connectorsA.Count == 0 || connectorsB.Count == 0) return result;

            var nearestBForA = new Dictionary<Connector, (Connector B, double Cost)>();
            foreach (var a in connectorsA)
            {
                Connector bestB = null;
                double bestCost = double.MaxValue;
                foreach (var b in connectorsB)
                {
                    if (!AreCompatible(a, b)) continue;
                    double c = GetPairCost(a, b);
                    if (c < bestCost)
                    {
                        bestCost = c;
                        bestB = b;
                    }
                }
                if (bestB != null)
                    nearestBForA[a] = (bestB, bestCost);
            }

            var nearestAForB = new Dictionary<Connector, (Connector A, double Cost)>();
            foreach (var b in connectorsB)
            {
                Connector bestA = null;
                double bestCost = double.MaxValue;
                foreach (var a in connectorsA)
                {
                    if (!AreCompatible(a, b)) continue;
                    double c = GetPairCost(a, b);
                    if (c < bestCost)
                    {
                        bestCost = c;
                        bestA = a;
                    }
                }
                if (bestA != null)
                    nearestAForB[b] = (bestA, bestCost);
            }

            // Mantém apenas pares mútuos (A escolhe B e B escolhe A).
            var mutual = new List<(Connector A, Connector B, double Cost)>();
            foreach (var kv in nearestBForA)
            {
                var a = kv.Key;
                var b = kv.Value.B;
                var c = kv.Value.Cost;
                if (nearestAForB.TryGetValue(b, out var back) && back.A == a)
                    mutual.Add((a, b, c));
            }

            if (mutual.Count == 0)
                return result;

            // Corta outliers para impedir trechos muito longos.
            var orderedCosts = mutual.Select(x => x.Cost).OrderBy(x => x).ToList();
            double median = orderedCosts[orderedCosts.Count / 2];
            double maxAllowed = Math.Max(median * 2.0, median + 0.05);

            foreach (var pair in mutual.OrderBy(x => x.Cost))
            {
                if (pair.Cost > maxAllowed) continue;
                result.Add(new ConnectorPair(pair.A, pair.B));
            }

            return result;
        }

        private static double GetPairCost(Connector a, Connector b)
        {
            double dist = a.Origin.DistanceTo(b.Origin);

            XYZ vecAB = b.Origin - a.Origin;
            if (vecAB.GetLength() < 1e-9)
                return dist;
            vecAB = vecAB.Normalize();

            XYZ dirA = GetConnectorDirection(a);
            XYZ dirB = GetConnectorDirection(b);

            // Ambos devem apontar para o segmento A->B (lado de frente de cada família).
            double dotA = dirA.Normalize().DotProduct(vecAB);
            double dotB = dirB.Normalize().DotProduct(vecAB);

            // Penaliza muito pares que não estão se encarando.
            double penaltyA = Math.Max(0.0, 0.5 - dotA) * 20.0;
            double penaltyB = Math.Max(0.0, 0.5 - dotB) * 20.0;

            return dist + penaltyA + penaltyB;
        }

        private static List<Connector> GetFacingSideConnectors(
            List<Connector> source,
            List<Connector> target,
            double minDot)
        {
            var result = new List<Connector>();
            if (source.Count == 0 || target.Count == 0) return result;

            XYZ sourceCenter = GetCenter(source);
            XYZ targetCenter = GetCenter(target);
            XYZ axis = (targetCenter - sourceCenter);
            if (axis.GetLength() < 1e-9) return result;
            axis = axis.Normalize();

            // O lado "de frente" sempre aponta para a outra família (source -> target).
            XYZ expected = axis;

            // Mantém conectores que apontam para o lado oposto.
            foreach (var c in source)
            {
                XYZ dir = GetConnectorDirection(c);
                if (dir.GetLength() < 1e-9) continue;
                dir = dir.Normalize();
                if (dir.DotProduct(expected) > minDot)
                    result.Add(c);
            }

            return result;
        }

        private static XYZ GetCenter(List<Connector> connectors)
        {
            XYZ acc = XYZ.Zero;
            foreach (var c in connectors)
                acc += c.Origin;
            return acc / connectors.Count;
        }

        private static XYZ GetConnectorDirection(Connector connector)
        {
            try
            {
                // CoordinateSystem.BasisZ aponta na direção de fluxo do conector
                return connector.CoordinateSystem.BasisZ;
            }
            catch
            {
                return XYZ.BasisZ;
            }
        }

        private static bool AreCompatible(Connector a, Connector b)
        {
            // Ambos devem ser do domínio de tubulação
            if (a.Domain != Domain.DomainPiping || b.Domain != Domain.DomainPiping)
                return false;

            // Evitar conectar um conector já conectado
            if (a.IsConnected || b.IsConnected)
                return false;

            return true;
        }

        /// <summary>
        /// Cria um tubo flexível entre dois conectores de tubulação e conecta as extremidades.
        /// FlexPipe.Create(doc, typeId, systemTypeId, levelId, startTangent, endTangent, points)
        ///   startTangent / endTangent = direções tangentes nas extremidades
        ///   points = lista de XYZ que formam a spine (inclui start e end)
        /// </summary>
        private static FlexPipe CreateFlexPipe(Document doc, Connector connA, Connector connB,
                                                ElementId selectedFlexTypeId,
                                                double selectedDiameterMm,
                                                out string diagnosticMessage)
        {
            diagnosticMessage = null;

            // ── FlexPipeType filtrado por categoria OST_FlexPipeCurves ─────────
            // FlexPipeType é compartilhado com conduítes/dutos; a categoria separa os tipos de tubulação.
            var allFlexTypes = new FilteredElementCollector(doc)
                .OfClass(typeof(FlexPipeType))
                .Cast<FlexPipeType>()
                .Where(t =>
                {
                    try
                    {
                        // Aceitar apenas tipos da categoria de tubulação flexível.
                        // O nome da categoria é localizado, mas "Pipe" identifica tubulação
                        // em qualquer idioma, enquanto "Duct" e "Conduit" identificam outros domínios.
                        string catName = t.Category?.Name ?? string.Empty;
                        return catName.IndexOf("Pipe", StringComparison.OrdinalIgnoreCase) >= 0
                            || catName.IndexOf("Tubula", StringComparison.OrdinalIgnoreCase) >= 0;
                    }
                    catch { return true; } // se não conseguir ler, inclui e deixa a API rejeitar
                })
                .ToList();

            if (selectedFlexTypeId != null && selectedFlexTypeId != ElementId.InvalidElementId)
                allFlexTypes = allFlexTypes.Where(t => t.Id == selectedFlexTypeId).ToList();

            if (allFlexTypes.Count == 0)
            {
                // Nenhum tipo de tubulação flexível real encontrado — diagnóstico útil
                var allNames = new FilteredElementCollector(doc)
                    .OfClass(typeof(FlexPipeType))
                    .Cast<FlexPipeType>()
                    .Select(t => $"{t.Name} (cat: {t.Category?.Name ?? "?"})");
                diagnosticMessage =
                    "Nenhum FlexPipeType da categoria 'Tubulações Flexíveis' encontrado no projeto.\n" +
                    "Tipos FlexPipeType presentes (outras categorias): " +
                    string.Join(", ", allNames) + "\n\n" +
                    "Carregue um tipo de Tubulação Flexível (Sistemas > Tubulação Flexível) no projeto.";
                return null;
            }

            // ── Nível ────────────────────────────────────────────────────────────
            ElementId levelId = doc.ActiveView?.GenLevel?.Id;
            if (levelId == null || levelId == ElementId.InvalidElementId)
            {
                levelId = new FilteredElementCollector(doc)
                    .OfClass(typeof(Level))
                    .Cast<Level>()
                    .OrderBy(l => l.Elevation)
                    .Select(l => l.Id)
                    .FirstOrDefault() ?? ElementId.InvalidElementId;
            }

            XYZ startPt = connA.Origin;
            XYZ endPt   = connB.Origin;

            double dist = startPt.DistanceTo(endPt);
            if (dist < 1e-4)
            {
                diagnosticMessage = "Os conectores estão muito próximos para criar a tubulação flexível.";
                return null;
            }

            XYZ dirAB = (endPt - startPt).Normalize();

            // Força comportamento "usuário": traçado direto entre os dois conectores.
            var pointsStraight = new List<XYZ> { startPt, endPt };

            // Testa combinações de tangente sem criar barriga/loop.
            var tangentPairs = new List<(XYZ Start, XYZ End)>
            {
                (dirAB, dirAB),
                (dirAB, dirAB.Negate())
            };

            // systemTypeId: InvalidElementId primeiro (conectores "Conexão"/genéricos)
            var systemTypeIds = new List<ElementId> { ElementId.InvalidElementId };
            systemTypeIds.AddRange(new FilteredElementCollector(doc)
                .OfClass(typeof(PipingSystemType))
                .Cast<PipingSystemType>()
                .Select(pst => pst.Id));

            var lastErrors = new List<string>();

            foreach (FlexPipeType fpt in allFlexTypes)
            {
                foreach (ElementId sysId in systemTypeIds)
                {
                    foreach (var tangents in tangentPairs)
                    {
                        string err;
                        FlexPipe fp = TryCreateFlexPipe(doc, fpt.Id, sysId, levelId,
                                                         tangents.Start, tangents.End, pointsStraight, out err);
                        if (fp != null)
                        {
                            SetFlexPipeDiameter(fp, selectedDiameterMm);
                            ConnectFlexPipeEnds(fp, connA, connB, startPt, endPt);
                            return fp;
                        }
                        if (err != null && !lastErrors.Contains(err)) lastErrors.Add(err);
                    }
                }
            }

            var flexNames = string.Join(", ", allFlexTypes.Select(t => t.Name));
            diagnosticMessage =
                $"FlexPipeTypes de tubulação: [{flexNames}]\n" +
                $"Último erro: {lastErrors.LastOrDefault() ?? "desconhecido"}";
            return null;
        }

        private static void ConnectFlexPipeEnds(FlexPipe fp, Connector connA, Connector connB,
                                                 XYZ startPt, XYZ endPt)
        {
            try
            {
                ConnectorManager fpCm = fp.ConnectorManager;
                Connector fpStart = GetClosestConnector(fpCm, startPt);
                Connector fpEnd   = GetClosestConnector(fpCm, endPt);

                if (fpStart != null && !connA.IsConnected && !fpStart.IsConnected)
                    fpStart.ConnectTo(connA);
                if (fpEnd != null && !connB.IsConnected && !fpEnd.IsConnected)
                    fpEnd.ConnectTo(connB);
            }
            catch { }
        }

        private static FlexPipe TryCreateFlexPipe(Document doc, ElementId typeId, ElementId systemTypeId,
            ElementId levelId, XYZ startTangent, XYZ endTangent, List<XYZ> points, out string error)
        {
            error = null;
            try
            {
                // Revit API signature: Create(Document, systemTypeId, flexPipeTypeId, levelId, ...)
                return FlexPipe.Create(doc, systemTypeId, typeId, levelId,
                                       startTangent, endTangent, points);
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return null;
            }
        }

        private static Connector GetClosestConnector(ConnectorManager cm, XYZ point)
        {
            Connector closest = null;
            double minDist = double.MaxValue;
            foreach (Connector c in cm.Connectors)
            {
                double d = c.Origin.DistanceTo(point);
                if (d < minDist) { minDist = d; closest = c; }
            }
            return closest;
        }

        private static void SetFlexPipeDiameter(FlexPipe fp, double diameterMm)
        {
            try
            {
                if (diameterMm <= 0) return;

                double dFt = UnitUtils.ConvertToInternalUnits(diameterMm, UnitTypeId.Millimeters);
                var p = fp.get_Parameter(BuiltInParameter.RBS_PIPE_DIAMETER_PARAM);
                if (p != null && !p.IsReadOnly)
                {
                    p.Set(dFt);
                    return;
                }

                p = fp.get_Parameter(BuiltInParameter.RBS_CURVE_DIAMETER_PARAM);
                if (p != null && !p.IsReadOnly)
                    p.Set(dFt);
            }
            catch { }
        }

        private static double GetDefaultDiameterMm(List<Connector> connectorsA, List<Connector> connectorsB)
        {
            foreach (var c in connectorsA.Concat(connectorsB))
            {
                try
                {
                    if (c.Radius > 0)
                        return UnitUtils.ConvertFromInternalUnits(c.Radius * 2.0, UnitTypeId.Millimeters);
                }
                catch { }
            }
            return 5.0;
        }

        private static FlexPipeType GetDefaultFlexPipeType(Document doc)
        {
            return new FilteredElementCollector(doc)
                .OfClass(typeof(FlexPipeType))
                .Cast<FlexPipeType>()
                .FirstOrDefault();
        }

        private static PipingSystemType GetDefaultPipingSystemType(Document doc)
        {
            return new FilteredElementCollector(doc)
                .OfClass(typeof(PipingSystemType))
                .Cast<PipingSystemType>()
                .FirstOrDefault();
        }

        private static string GetElementName(Element e)
        {
            return e is FamilyInstance fi ? fi.Symbol?.FamilyName ?? e.Name : e.Name;
        }

        // ---------------------------------------------------------------
        // Inner types
        // ---------------------------------------------------------------

        private class ConnectorPair
        {
            public Connector ConnectorA { get; }
            public Connector ConnectorB { get; }

            public ConnectorPair(Connector a, Connector b)
            {
                ConnectorA = a;
                ConnectorB = b;
            }
        }

        /// <summary>
        /// Filtro que aceita apenas instâncias de família (FamilyInstance).
        /// </summary>
        private class FamilyInstanceSelectionFilter : ISelectionFilter
        {
            public bool AllowElement(Element elem) => elem is FamilyInstance;
            public bool AllowReference(Reference reference, XYZ position) => false;
        }

        private class WarningSwallower : IFailuresPreprocessor
        {
            public FailureProcessingResult PreprocessFailures(FailuresAccessor failuresAccessor)
            {
                var failures = failuresAccessor.GetFailureMessages();
                foreach (var f in failures)
                {
                    if (f.GetSeverity() == FailureSeverity.Warning)
                        failuresAccessor.DeleteWarning(f);
                }

                return FailureProcessingResult.Continue;
            }
        }
    }
}
