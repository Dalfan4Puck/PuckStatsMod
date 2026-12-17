using System;
using System.Linq;
using StatsTooltip;

static class BoardTests {
    public static void Run() {
        var board = new BoardWire();
        var previous = new BoardWire();
        var client = new BoardWire();
        var buffer = new byte[BoardWire.MaxBytes];
        string id = "76561198000000001";
        string other = "cpu-A";
        void Require(bool ok) { if (!ok) throw new Exception("scoreboard delta"); }
        int Push(string focus = null, bool overlay = false) {
            int len = board.Delta(previous, buffer, overlay, focus);
            if (len > 0) {
                client.Decode(buffer, len, (_,__,___) => {});
                board.Delta(previous, null, overlay, focus);
            }
            Require(board.Delta(previous, buffer, overlay, focus) == 0);
            return len;
        }
        for (int i = 0; i < BoardWire.TeamFields; ++i) {
            board.Row(BoardWire.Blue)[i] = i + 1;
            board.Row(BoardWire.Red)[i] = 2 * i + 1;
        }
        for (int i = 0; i < BoardWire.PlayerFields; ++i) {
            board.Row(id)[i] = i + 1;
            board.Row(other)[i] = 8192 + i;
        }
        board.Row(id)[BoardWire.PossessionIndex] = 67931;
        var older = new BoardWire { IncludeFeeds = false };
        int oldLength = board.Delta(older,buffer,false,id);
        var oldClient = new BoardWire();
        oldClient.Decode(buffer,oldLength,(_,__,mask) => Require(mask < (1 << BoardWire.PlayerFeeds)));
        board.Delta(older,null,false,id);
        board.Row(id)[BoardWire.PlayerFeeds]++;
        Require(board.Delta(older,buffer,false,id)==0);
        oldLength = board.Delta(older,buffer,false,null);
        oldClient.Decode(buffer,oldLength,(_,__,mask) => Require(mask < (1 << BoardWire.TeamFeeds)));
        Console.WriteLine("PASS  prior scoreboard protocol omits feed columns and feed-only updates");
        Require(BoardWire.Capability("2.00") == -1 && BoardWire.Capability("2.09") == -1);
        for (int n = 1; n <= 8; n++) {
            int level = BoardWire.Capability("2.0" + n);
            Require(level == (n < 5 ? 0 : n < 7 ? 1 : 2));
            var peer = new BoardWire();
            peer.Negotiate(level);
            foreach (string key in new[] { id, BoardWire.Blue }) {
                string target = key == id ? id : null;
                int last = key == id ? BoardWire.PlayerChecks : BoardWire.TeamChecks;
                int bytes = board.Delta(peer,buffer,false,target);
                int end = level==2 ? board.Row(key).Length : last+(level==1?0:-3);
                oldClient.Decode(buffer,bytes,(_,__,mask) => Require(mask == (1 << end) - 1));
                board.Delta(peer,null,false,target);
                board.Row(key)[last]++;
                Require((board.Delta(peer,buffer,false,target)>0) == (level == 2));
            }
        }
        Console.WriteLine("PASS  2.01–2.06 omit check columns and check-only updates, 2.07 and 2.08 receive both");
        board.Row(id)[BoardWire.FinalPoints] = 0;
        board.Row(other)[BoardWire.FinalPoints] = 0;
        var tab = new BoardWire();
        var displayed = new BoardWire();
        int visible = board.Delta(tab,buffer,false,null,true);
        displayed.Decode(buffer,visible,(key,_,mask)=>{
            if(key==id || key==other)Require(mask==(BoardWire.OverlayMask|1));
        });
        board.Delta(tab,null,false,null,true);
        Require(board.Delta(tab,buffer,false,null,true)==0 && displayed.Row(id)[0]==board.Row(id)[0]);
        Require(displayed.Row(id)[BoardWire.PlayerChecks]==0 && displayed.Row(id)[1]==0);
        Require(displayed.Row(BoardWire.Blue)[BoardWire.TeamHits]>0);
        board.Row(id)[BoardWire.PlayerChecks]++;
        Require(board.Delta(tab,buffer,false,null,true)==0);
        int remaining=board.Delta(tab,buffer,false,id);
        displayed.Decode(buffer,remaining,(key,_,mask)=>Require(key==id && (mask&(BoardWire.OverlayMask|1))==0));
        Require(displayed.Row(id).SequenceEqual(board.Row(id)));
        int priorShot=board.Row(id)[0];
        board.Row(id)[0]=0;
        Require(board.Delta(tab,buffer,true,null)==0);
        int corrected=board.Delta(tab,buffer,false,null,true);
        displayed.Decode(buffer,corrected,(key,_,mask)=>Require(key==id && mask==1));
        Require(displayed.Row(id)[0]==0);
        board.Row(id)[0]=priorShot;
        Console.WriteLine($"PASS  visible columns {visible} bytes for two complete team rows and two players, no details until hovered");
        int team = Push();
        Require(client.Rows.Count == 2 && client.Row(BoardWire.Blue).SequenceEqual(board.Row(BoardWire.Blue)));
        int detail = Push(id);
        Require(!client.Rows.ContainsKey(other) && client.Row(id).SequenceEqual(board.Row(id)));
        int overlay = Push(null, true);
        Require(client.Row(other)[0] == 0 && client.Row(other)[BoardWire.SaveIndex] == 8209);
        Push(other);
        Require(client.Row(other).SequenceEqual(board.Row(other)));
        board.Row(id)[2] = 0;
        int correction = Push(id);
        Require(client.Row(id)[2] == 0);
        Require(Push(id) == 0 && Push() == 0);
        Console.WriteLine($"PASS  board {team} bytes, hover {detail} bytes, correction {correction} bytes, unchanged 0");
        Console.WriteLine("PASS  team / player isolation, overlay, UTF8 id, correction to zero");
        var olderPeer = new BoardWire();
        olderPeer.Negotiate(BoardWire.Capability("2.06"));
        board.Delta(olderPeer,null,false,id);
        foreach (double points in new[] { 0, -5.5, -10, 155.25, 8.25, 1000, 22.5 }) {
            int code = BoardWire.EncodePoints(points);
            Require(code != 0 && BoardWire.DecodePoints(code) == points);
            board.Row(id)[BoardWire.FinalPoints] = code;
            Require(board.Delta(olderPeer, buffer, false, id) == 0);
            Require(board.Delta(previous, buffer, false, null, true) == 0);
            Require(Push(id) > 0 && client.Row(id)[BoardWire.FinalPoints] == code);
        }
        board.Row(id)[BoardWire.FinalPoints] = 0;
        Require(Push(id) > 0 && client.Row(id)[BoardWire.FinalPoints] == 0);
        Console.WriteLine("PASS  final points only on hover, including negative, zero and winning goal bonuses");
        for (int n = 0; n < 150; n++) board.Row("bench-" + n)[0] = 3;
        Require(Push("unknown") == 0 && Push() == 0);
        board.Row(id)[0] = 3;
        Require(Push(id) > 0 && client.Rows.Count == 4 && previous.Rows.Count == 4);
        Console.WriteLine("PASS  team and single-card requests skip 150 unrelated rows");
        previous.Reset(); client.Reset();
        Require(Push(id) > 0 && client.Row(id).SequenceEqual(board.Row(id)));
        var rng = new Random(21);
        for (int i=0;i<5000;i++) {
            string key = i % 3 == 0 ? BoardWire.Red : id;
            int[] r = board.Row(key);
            r[rng.Next(r.Length)] = rng.Next(0, int.MaxValue);
            Push(key == id ? id : null);
            Require(client.Row(key).SequenceEqual(r));
        }
        Console.WriteLine("PASS  reconnect and 5000 deterministic sparse scoreboard changes");
        bool rejected = false;
        try { client.Decode(new byte[] {2, 9}, 2, (_,__,___) => {}); }
        catch (FormatException) { rejected = true; }
        Require(rejected);
        Console.WriteLine("PASS  truncated scoreboard frame");
    }
}
