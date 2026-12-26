using SoulsFormats;

partial class Program
{
    static void CheckConfirmation(List<EMEVD.Instruction> code,Arena d)
    {
        Check(arrivalRequest>ShadowSide(15)+1 && arrivalReply+2<partyFlags,"Arrival flag range");
        var labels=code.Select((op,k)=>(op,k)).Where(x=>x.op.Bank==1014).ToDictionary(x=>x.op.ID,x=>x.k);
        // Execute the serialized event up to its next wait or restart.
        int Run(bool client,int expected,int count,int replies,bool inside,int blocked,bool online=true,int late=-1,float becomeGuest=-1)
        {
            var flags=new HashSet<int>{active+Tier(d)};
            if(blocked>0)flags.Add(blocked);
            for(int i=0;i<expected;i++)flags.Add(expectedGuests+i);
            void Respond(){
                for(int i=0;i<3;i++)if((replies&(1<<i))!=0)flags.Add(arrivalReply+i);
            }
            if(client){flags.Add(arrivalRequest);Respond();}
            int sent=0;
            for(int k=0;k<code.Count;k++){
                var op=code[k];var a=op.ArgData;
                bool Has()=>flags.Contains(Int(a,4))==(a[1]==1);
                switch(op.Bank,op.ID){
                    case (2000,2):case (1014,_):case (1001,2):break;
                    case (1003,105):if(client)k=labels[a[0]];break;
                    case (1003,101):if(Has())k=labels[a[0]];break;
                    case (1000,103):k=labels[a[0]];break;
                    case (1003,6):if(client)return a[0]==1?-1:sent;break;
                    case (1003,2):if(Has())return sent;break;
                    case (1003,1):if(Has())k+=a[0];break;
                    case (1003,5):if(a[1]==1?client:online)k+=a[0];break;
                    case (1003,9):if(count<a[2])k+=a[0];break;
                    case (1003,202):
                        Check(a[1]==1 && Int(a,4)==10000 && Int(a,8)==ArrivalZone(d) && Int(a,12)==1,"Local arrival");
                        if(inside)k+=a[0];break;
                    case (1000,3):k+=a[0];break;
                    case (1000,4):return sent;
                    case (3,0):if(unchecked((sbyte)a[0])==0 && !Has())return sent;break;
                    case (3,6):case (0,0):return sent;
                    case (1001,0):
                        if(BitConverter.ToSingle(a)==becomeGuest)client=true;
                        if(BitConverter.ToSingle(a)==4f)Respond();
                        if(BitConverter.ToSingle(a)==1f && late>=0)flags.Add(late);
                        break;
                    case (2003,63):
                        Check(!client && Int(a)==arrivalReply && Int(a,4)==arrivalReply+2 && a[8]==0,"Reset votes");
                        for(int j=0;j<3;j++)flags.Remove(arrivalReply+j);
                        break;
                    case (2003,69):
                        int id=Int(a,4);
                        if(id==arrivalRequest){Check(!client,"Host request");if(a[8]==0)flags.Remove(id);else flags.Add(id);}
                        else{
                            Check(sent==0 && a[8]==1 && (client?id>=arrivalReply && id<=arrivalReply+2:id==partyReady),"Confirmation author");
                            sent=id;
                        }
                        break;
                    default:throw new Exception("Arrival opcode "+op.Bank+"/"+op.ID);
                }
            }
            return sent;
        }
        for(int mask=0;mask<8;mask++){
            int free=Enumerable.Range(0,3).FirstOrDefault(i=>(mask&(1<<i))==0,-1);
            Check(Run(true,0,0,mask,true,0)==(free<0?0:arrivalReply+free),"Reply exactly once");
            Check(Run(true,0,0,mask,false,0)==0,"Guest still loading");
            for(int n=1;n<=3;n++)
            for(int count=0;count<=3;count++){
                int need=(1<<n)-1;
                bool ok=(mask&need)==need && (n==1||count>=n);
                Check(Run(false,n,count,mask,true,0)==(ok?partyReady:0),"Party replies");
            }
        }
        foreach(float delay in new[]{2f,.5f,4f,1f}){
            Check(Run(false,1,0,1,true,0,becomeGuest:delay)==-1,"Role change must retry as guest");
            Check(Run(true,1,0,0,true,0)==arrivalReply,"Former host can answer the next request");
        }
        foreach(int flag in new[]{arrivalCancelled,retreat,cleared,partyReady})
            Check(Run(false,1,1,1,true,flag)==0 && Run(false,1,1,1,true,0,true,flag)==0,"Stop confirmation");
        Check(Run(false,1,1,1,false,0)==0 && Run(false,1,0,1,true,0,false)==0 &&
              Run(false,0,0,1,true,0)==0,"Absent host, disconnect or solo");
    }
}
